using housing_scheme_tracker_dal.Documents;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace housing_scheme_tracker_dal.Migrations;

/// <summary>
/// A one-off data change (TSD §4.6). Must be safe to run twice, and must never delete or overwrite data
/// in a way that cannot be undone, because there are no backups (TSD §1.3).
/// </summary>
public interface IMigration
{
    /// <summary>Runs in ascending order; never reuse a number.</summary>
    Int32 Number { get; }

    String Name { get; }

    Task RunAsync(IMongoDatabase database, CancellationToken cancellationToken);
}

/// <summary>
/// Runs, in order, every <see cref="IMigration"/> not yet recorded in the <c>migrations</c> collection
/// (TSD §4.6). A lock document stops two API instances running migrations at the same time.
/// </summary>
public sealed class MigrationRunner(
    IMongoDatabase database,
    IEnumerable<IMigration> migrations,
    TimeProvider time,
    ILogger<MigrationRunner> logger)
{
    private const String LockId = "lock";
    private static readonly TimeSpan LockLifetime = TimeSpan.FromMinutes(10);

    private IMongoCollection<MigrationRecord> Collection => database.GetCollection<MigrationRecord>(Collections.Migrations);

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        List<IMigration> ordered = migrations.OrderBy(m => m.Number).ToList();
        if (ordered.Count == 0)
        {
            return;
        }

        await AcquireLockAsync(cancellationToken);
        try
        {
            HashSet<String> done = (await Collection
                    .Find(Builders<MigrationRecord>.Filter.Ne(r => r.Id, LockId))
                    .Project(r => r.Id)
                    .ToListAsync(cancellationToken))
                .ToHashSet(StringComparer.Ordinal);

            foreach (IMigration migration in ordered)
            {
                String id = $"{migration.Number:D4}-{migration.Name}";
                if (done.Contains(id))
                {
                    continue;
                }

                logger.LogInformation("Running migration {Migration}", id);
                await migration.RunAsync(database, cancellationToken);
                await Collection.InsertOneAsync(
                    new MigrationRecord { Id = id, CompletedAt = time.GetUtcNow().UtcDateTime },
                    cancellationToken: cancellationToken);
            }
        }
        finally
        {
            await Collection.DeleteOneAsync(r => r.Id == LockId, CancellationToken.None);
        }
    }

    private async Task AcquireLockAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            DateTime now = time.GetUtcNow().UtcDateTime;

            // Take the lock if it is free or has expired (a crashed instance).
            try
            {
                await Collection.FindOneAndUpdateAsync(
                    Builders<MigrationRecord>.Filter.And(
                        Builders<MigrationRecord>.Filter.Eq(r => r.Id, LockId),
                        Builders<MigrationRecord>.Filter.Lt(r => r.CompletedAt, now)),
                    Builders<MigrationRecord>.Update.Set(r => r.CompletedAt, now + LockLifetime),
                    new FindOneAndUpdateOptions<MigrationRecord> { IsUpsert = true },
                    cancellationToken);
                return;
            }
            catch (MongoCommandException exception) when (exception.Code == 11000)
            {
                logger.LogInformation("Waiting for another instance to finish migrations");
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            }
        }
    }

    /// <summary>A completed migration, or the lock (whose <see cref="CompletedAt"/> is its expiry).</summary>
    private sealed class MigrationRecord
    {
        [BsonId]
        public String Id { get; set; } = String.Empty;

        public DateTime CompletedAt { get; set; }

        [BsonExtraElements]
        public BsonDocument? Extra { get; set; }
    }
}
