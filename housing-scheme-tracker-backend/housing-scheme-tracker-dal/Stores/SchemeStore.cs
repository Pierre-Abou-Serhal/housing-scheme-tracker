using Common.Enums;
using housing_scheme_tracker_dal.Documents;
using housing_scheme_tracker_dal.Indexes;
using MongoDB.Bson;
using MongoDB.Driver;

namespace housing_scheme_tracker_dal.Stores;

/// <summary>Homes and GDV summed per tenure for one status (TSD §4.4).</summary>
public sealed record StatusTotalsRow(
    SchemeStatus Status,
    Int32 SchemeCount,
    IReadOnlyDictionary<Tenure, (Int32 Homes, Decimal Gdv)> ByTenure);

/// <summary>
/// Schemes. Every method takes the organisation and adds it to the filter; there is no way to read or
/// change another organisation's schemes (TSD §5.6).
/// </summary>
public sealed class SchemeStore(Dal dal)
{
    public const String NameIndex = "schemes_organisation_name";

    private IMongoCollection<SchemeDocument> Collection => dal.Collection<SchemeDocument>(Collections.Schemes);

    public Task InsertAsync(IClientSessionHandle session, SchemeDocument scheme, CancellationToken cancellationToken = default) =>
        Collection.InsertOneAsync(session, scheme, cancellationToken: cancellationToken);

    public async Task<SchemeDocument?> GetAsync(Guid organisationId, Guid id, CancellationToken cancellationToken = default) =>
        await Collection.Find(s => s.OrganisationId == organisationId && s.Id == id).FirstOrDefaultAsync(cancellationToken);

    /// <summary>Whether another scheme in the organisation already has this name, ignoring case (FSD V-03).</summary>
    public async Task<Boolean> NameExistsAsync(
        Guid organisationId, String name, Guid? exceptId = null, CancellationToken cancellationToken = default)
    {
        FilterDefinitionBuilder<SchemeDocument> filter = Builders<SchemeDocument>.Filter;
        FilterDefinition<SchemeDocument> query = filter.Eq(s => s.OrganisationId, organisationId) & filter.Eq(s => s.Name, name);
        if (exceptId is { } id)
        {
            query &= filter.Ne(s => s.Id, id);
        }

        return await Collection
            .Find(query, new FindOptions { Collation = IndexInitializer.CaseInsensitive })
            .AnyAsync(cancellationToken);
    }

    /// <summary>One page of schemes with the given statuses, most recently updated first.</summary>
    public async Task<List<SchemeDocument>> ListAsync(
        Guid organisationId,
        IReadOnlyCollection<SchemeStatus> statuses,
        Int32 skip,
        Int32 limit,
        CancellationToken cancellationToken = default) =>
        await Collection.Find(Filter(organisationId, statuses))
            .Sort(Builders<SchemeDocument>.Sort.Descending(s => s.UpdatedAt).Ascending(s => s.Name))
            .Skip(skip)
            .Limit(limit)
            .ToListAsync(cancellationToken);

    public Task<Int64> CountAsync(
        Guid organisationId, IReadOnlyCollection<SchemeStatus> statuses, CancellationToken cancellationToken = default) =>
        Collection.CountDocumentsAsync(Filter(organisationId, statuses), cancellationToken: cancellationToken);

    /// <summary>
    /// Homes and GDV per tenure for each status, over every matching scheme (TSD §4.4). <c>$sum</c> on
    /// Decimal128 values is exact.
    /// </summary>
    public async Task<List<StatusTotalsRow>> TotalsByStatusAsync(
        Guid organisationId, IReadOnlyCollection<SchemeStatus> statuses, CancellationToken cancellationToken = default)
    {
        BsonDocument group = new() { { "_id", "$status" }, { "count", new BsonDocument("$sum", 1) } };
        foreach (Tenure tenure in TenureExtensions.All)
        {
            String key = tenure.ApiKey();
            group.Add($"{key}Homes", new BsonDocument("$sum", $"$tenures.{key}.homes"));
            group.Add($"{key}Gdv", new BsonDocument("$sum", $"$metrics.gdv.{key}"));
        }

        List<BsonDocument> rows = await Collection.Aggregate()
            .Match(Filter(organisationId, statuses))
            .Group(group)
            .ToListAsync(cancellationToken);

        return rows.Select(row => new StatusTotalsRow(
                UpperSnakeEnumSerializer<SchemeStatus>.Parse(row["_id"].AsString),
                row["count"].ToInt32(),
                TenureExtensions.All.ToDictionary(
                    tenure => tenure,
                    tenure => (row[$"{tenure.ApiKey()}Homes"].ToInt32(), row[$"{tenure.ApiKey()}Gdv"].ToDecimal()))))
            .ToList();
    }

    private static FilterDefinition<SchemeDocument> Filter(Guid organisationId, IReadOnlyCollection<SchemeStatus> statuses) =>
        Builders<SchemeDocument>.Filter.Eq(s => s.OrganisationId, organisationId)
        & Builders<SchemeDocument>.Filter.In(s => s.Status, statuses);
}
