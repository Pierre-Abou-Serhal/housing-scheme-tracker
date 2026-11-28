using MongoDB.Bson;
using MongoDB.Driver;

namespace housing_scheme_tracker_dal;

/// <summary>
/// Wraps the MongoDB client and database: collection access, the readiness ping and
/// transactions (TSD §4.5). Stores use this class; nothing else talks to the driver directly.
/// </summary>
public sealed class Dal(IMongoClient client, IMongoDatabase database)
{
    public IMongoCollection<TDocument> Collection<TDocument>(String name) =>
        database.GetCollection<TDocument>(name);

    /// <summary>
    /// Sends <c>ping</c> to the database. Throws if MongoDB cannot be reached in time.
    /// </summary>
    public Task PingAsync(CancellationToken cancellationToken = default) =>
        database.RunCommandAsync<BsonDocument>(
            new BsonDocument("ping", 1),
            cancellationToken: cancellationToken);

    /// <summary>
    /// <c>true</c> when <paramref name="exception"/> is a unique-index violation (code 11000), optionally on
    /// the index named <paramref name="indexName"/>. The index is the final check against duplicates
    /// saved at the same moment (TSD §4.5).
    /// </summary>
    public static Boolean IsDuplicateKey(Exception exception, String? indexName = null)
    {
        (Int32? code, String? message) = exception switch
        {
            MongoWriteException write => ((Int32?)write.WriteError?.Code, write.WriteError?.Message),
            MongoCommandException command => (command.Code, command.ErrorMessage),
            _ => (null, null),
        };

        return code == 11000
               && (indexName is null || (message?.Contains(indexName, StringComparison.Ordinal) ?? false));
    }

    /// <summary>
    /// Runs <paramref name="work"/> in one multi-document transaction, retrying on transient errors.
    /// Requires MongoDB to run as a replica set (TSD §4.1).
    /// </summary>
    public async Task<TResult> RunInTransactionAsync<TResult>(
        Func<IClientSessionHandle, CancellationToken, Task<TResult>> work,
        CancellationToken cancellationToken = default)
    {
        using IClientSessionHandle session =
            await client.StartSessionAsync(cancellationToken: cancellationToken);

        return await session.WithTransactionAsync(work, cancellationToken: cancellationToken);
    }
}
