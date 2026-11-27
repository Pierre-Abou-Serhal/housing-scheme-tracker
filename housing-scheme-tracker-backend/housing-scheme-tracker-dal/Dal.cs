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
