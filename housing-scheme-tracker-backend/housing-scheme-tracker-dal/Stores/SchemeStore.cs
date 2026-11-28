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

    /// <summary>
    /// Replaces name, address, tenure mix, stored figures and search text, only if the scheme still has
    /// <paramref name="expectedVersion"/>; the version goes up by one (FSD §4.5, TSD §4.5).
    /// Returns <c>false</c> if nothing matched: the scheme changed meanwhile, or does not exist.
    /// </summary>
    public async Task<Boolean> UpdateDetailsAsync(
        IClientSessionHandle session, SchemeDocument changed, Int32 expectedVersion, CancellationToken cancellationToken = default)
    {
        UpdateResult result = await Collection.UpdateOneAsync(
            session,
            VersionFilter(changed.OrganisationId, changed.Id, expectedVersion),
            Builders<SchemeDocument>.Update
                .Set(s => s.Name, changed.Name)
                .Set(s => s.AddressLine1, changed.AddressLine1)
                .Set(s => s.AddressLine2, changed.AddressLine2)
                .Set(s => s.Town, changed.Town)
                .Set(s => s.Postcode, changed.Postcode)
                .Set(s => s.Tenures, changed.Tenures)
                .Set(s => s.Metrics, changed.Metrics)
                .Set(s => s.SearchText, changed.SearchText)
                .Set(s => s.UpdatedAt, changed.UpdatedAt)
                .Set(s => s.UpdatedBy, changed.UpdatedBy)
                .Inc(s => s.Version, 1),
            cancellationToken: cancellationToken);

        return result.MatchedCount == 1;
    }

    /// <summary>Sets the status, only if the scheme still has <paramref name="expectedVersion"/> (FSD §4.3, §4.5).</summary>
    public async Task<Boolean> UpdateStatusAsync(
        IClientSessionHandle session,
        Guid organisationId,
        Guid id,
        Int32 expectedVersion,
        SchemeStatus status,
        SchemeStatus? onHoldFromStatus,
        DateTime updatedAt,
        PersonRefDocument updatedBy,
        CancellationToken cancellationToken = default)
    {
        UpdateResult result = await Collection.UpdateOneAsync(
            session,
            VersionFilter(organisationId, id, expectedVersion),
            Builders<SchemeDocument>.Update
                .Set(s => s.Status, status)
                .Set(s => s.OnHoldFromStatus, onHoldFromStatus)
                .Set(s => s.UpdatedAt, updatedAt)
                .Set(s => s.UpdatedBy, updatedBy)
                .Inc(s => s.Version, 1),
            cancellationToken: cancellationToken);

        return result.MatchedCount == 1;
    }

    /// <summary>Deletes the scheme, only if it still has <paramref name="expectedVersion"/> (FSD §4.4).</summary>
    public async Task<Boolean> DeleteAsync(
        IClientSessionHandle session, Guid organisationId, Guid id, Int32 expectedVersion, CancellationToken cancellationToken = default)
    {
        DeleteResult result = await Collection.DeleteOneAsync(
            session, VersionFilter(organisationId, id, expectedVersion), cancellationToken: cancellationToken);

        return result.DeletedCount == 1;
    }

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

    /// <summary>One page of matching schemes, in the requested order (FSD §5.4, §10.5).</summary>
    public async Task<List<SchemeDocument>> ListAsync(SchemeQuery query, Int32 skip, Int32 limit, CancellationToken cancellationToken = default) =>
        await Sorted(query).Skip(skip).Limit(limit).AppendStage<SchemeDocument>(UnsetStatusOrder).ToListAsync(cancellationToken);

    /// <summary>
    /// Every matching scheme, in the requested order, read one batch at a time so a large export never sits
    /// in memory (TSD §4.4).
    /// </summary>
    public Task<IAsyncCursor<SchemeDocument>> StreamAsync(SchemeQuery query, CancellationToken cancellationToken = default) =>
        Sorted(query).AppendStage<SchemeDocument>(UnsetStatusOrder).ToCursorAsync(cancellationToken);

    public Task<Int64> CountAsync(SchemeQuery query, CancellationToken cancellationToken = default) =>
        Collection.CountDocumentsAsync(Filter(query.OrganisationId, query.Statuses, query.Search), cancellationToken: cancellationToken);

    /// <summary>
    /// Homes and GDV per tenure for each status, over every matching scheme (TSD §4.4). <c>$sum</c> on
    /// Decimal128 values is exact.
    /// </summary>
    public async Task<List<StatusTotalsRow>> TotalsByStatusAsync(
        Guid organisationId, IReadOnlyCollection<SchemeStatus> statuses, String? search = null, CancellationToken cancellationToken = default)
    {
        BsonDocument group = new() { { "_id", "$status" }, { "count", new BsonDocument("$sum", 1) } };
        foreach (Tenure tenure in TenureExtensions.All)
        {
            String key = tenure.ApiKey();
            group.Add($"{key}Homes", new BsonDocument("$sum", $"$tenures.{key}.homes"));
            group.Add($"{key}Gdv", new BsonDocument("$sum", $"$metrics.gdv.{key}"));
        }

        List<BsonDocument> rows = await Collection.Aggregate()
            .Match(Filter(organisationId, statuses, search))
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

    private static FilterDefinition<SchemeDocument> VersionFilter(Guid organisationId, Guid id, Int32 expectedVersion) =>
        Builders<SchemeDocument>.Filter.Eq(s => s.OrganisationId, organisationId)
        & Builders<SchemeDocument>.Filter.Eq(s => s.Id, id)
        & Builders<SchemeDocument>.Filter.Eq(s => s.Version, expectedVersion);

    private const String StatusOrderField = "statusOrder";

    private static readonly BsonDocument UnsetStatusOrder = new("$unset", StatusOrderField);

    /// <summary>
    /// The matching schemes in order. Sorting by status uses lifecycle order (FSD §3.6), worked out from the
    /// stored code. Sorting by name ignores case. Ties are broken by name, then by id, so pages never overlap.
    /// </summary>
    private IAggregateFluent<BsonDocument> Sorted(SchemeQuery query)
    {
        String field = query.Sort switch
        {
            SchemeSort.Name => "name",
            SchemeSort.Status => StatusOrderField,
            SchemeSort.TotalHomes => "metrics.totalHomes",
            SchemeSort.AffordablePercentHomes => "metrics.affordablePercentHomes",
            SchemeSort.TotalGdv => "metrics.totalGdv",
            _ => "updatedAt",
        };

        Int32 direction = query.Descending ? -1 : 1;
        BsonDocument sort = new() { { field, direction } };
        if (field != "name")
        {
            sort.Add("name", 1);
        }

        sort.Add("_id", 1);

        // Names compare ignoring case, both for the name sort and for breaking ties.
        AggregateOptions options = new() { Collation = IndexInitializer.CaseInsensitive };
        IAggregateFluent<BsonDocument> pipeline = Collection.Aggregate(options)
            .Match(Filter(query.OrganisationId, query.Statuses, query.Search))
            .As<BsonDocument>();

        if (query.Sort == SchemeSort.Status)
        {
            BsonArray lifecycle = new(SchemeStatusExtensions.All.Select(status => status.Code()));
            pipeline = pipeline.AppendStage<BsonDocument>(new BsonDocument("$addFields",
                new BsonDocument(StatusOrderField, new BsonDocument("$indexOfArray", new BsonArray { lifecycle, "$status" }))));
        }

        return pipeline.Sort(sort);
    }

    /// <summary>
    /// The organisation's schemes with these statuses and, when given, containing the search text anywhere in
    /// the lower-case search copy (TSD §4.2). The text is escaped, so it is never read as a pattern.
    /// </summary>
    private static FilterDefinition<SchemeDocument> Filter(Guid organisationId, IReadOnlyCollection<SchemeStatus> statuses, String? search = null)
    {
        FilterDefinition<SchemeDocument> filter = Builders<SchemeDocument>.Filter.Eq(s => s.OrganisationId, organisationId)
                                                  & Builders<SchemeDocument>.Filter.In(s => s.Status, statuses);

        if (!String.IsNullOrWhiteSpace(search))
        {
            String pattern = System.Text.RegularExpressions.Regex.Escape(search.Trim().ToLowerInvariant());
            filter &= Builders<SchemeDocument>.Filter.Regex(s => s.SearchText, new BsonRegularExpression(pattern, "i"));
        }

        return filter;
    }
}

/// <summary>What the pipeline shows: statuses, optional search text, and order (FSD §5.4, §10.5).</summary>
public sealed record SchemeQuery(
    Guid OrganisationId,
    IReadOnlyCollection<SchemeStatus> Statuses,
    String? Search,
    SchemeSort Sort,
    Boolean Descending);
