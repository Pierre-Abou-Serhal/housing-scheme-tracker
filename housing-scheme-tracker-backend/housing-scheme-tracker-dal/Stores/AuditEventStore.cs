using Common.Enums;
using housing_scheme_tracker_dal.Documents;
using MongoDB.Driver;

namespace housing_scheme_tracker_dal.Stores;

/// <summary>
/// Audit events (FSD §3.7). Insert-only: there are deliberately no update or delete methods (BRD FR-7.4).
/// Events are written in the same transaction as the change they record (TSD §4.5). Every read is limited
/// to one organisation and returns the newest first.
/// </summary>
public sealed class AuditEventStore(Dal dal)
{
    private static readonly FilterDefinitionBuilder<AuditEventDocument> Filter = Builders<AuditEventDocument>.Filter;

    private static readonly SortDefinition<AuditEventDocument> NewestFirst =
        Builders<AuditEventDocument>.Sort.Descending(e => e.OccurredAt).Descending(e => e.Id);

    private IMongoCollection<AuditEventDocument> Collection =>
        dal.Collection<AuditEventDocument>(Collections.AuditEvents);

    public Task InsertAsync(IClientSessionHandle session, AuditEventDocument auditEvent, CancellationToken cancellationToken = default) =>
        Collection.InsertOneAsync(session, auditEvent, cancellationToken: cancellationToken);

    /// <summary>The events of one scheme or user, one page at a time (TSD index <c>auditEvents_entity</c>).</summary>
    public Task<(List<AuditEventDocument> Items, Int64 Total)> ListForEntityAsync(
        Guid organisationId, AuditEntityType entityType, Guid entityId, Int32 skip, Int32 limit, CancellationToken cancellationToken = default) =>
        PageAsync(ForEntity(organisationId, entityType, entityId), skip, limit, cancellationToken);

    /// <summary>Every event of one scheme or user. Used for a deleted scheme, whose history is shown in full.</summary>
    public Task<List<AuditEventDocument>> ListAllForEntityAsync(
        Guid organisationId, AuditEntityType entityType, Guid entityId, CancellationToken cancellationToken = default) =>
        Collection.Find(ForEntity(organisationId, entityType, entityId)).Sort(NewestFirst).ToListAsync(cancellationToken);

    /// <summary>
    /// Events with any of the given actions, one page at a time (TSD index <c>auditEvents_action</c>), for
    /// example <c>SCHEME_DELETED</c> for deleted schemes, or every user action for user activity.
    /// </summary>
    public Task<(List<AuditEventDocument> Items, Int64 Total)> ListByActionAsync(
        Guid organisationId, AuditEntityType entityType, IReadOnlyCollection<AuditAction> actions, Int32 skip, Int32 limit,
        CancellationToken cancellationToken = default) =>
        PageAsync(
            Filter.Eq(e => e.OrganisationId, organisationId)
            & Filter.Eq(e => e.EntityType, entityType)
            & Filter.In(e => e.Action, actions),
            skip, limit, cancellationToken);

    /// <summary>The latest event with this action for one scheme or user, or <c>null</c>.</summary>
    public async Task<AuditEventDocument?> FindLatestAsync(
        Guid organisationId, AuditEntityType entityType, Guid entityId, AuditAction action, CancellationToken cancellationToken = default) =>
        await Collection.Find(ForEntity(organisationId, entityType, entityId) & Filter.Eq(e => e.Action, action))
            .Sort(NewestFirst)
            .FirstOrDefaultAsync(cancellationToken);

    private static FilterDefinition<AuditEventDocument> ForEntity(Guid organisationId, AuditEntityType entityType, Guid entityId) =>
        Filter.Eq(e => e.OrganisationId, organisationId)
        & Filter.Eq(e => e.EntityType, entityType)
        & Filter.Eq(e => e.EntityId, entityId);

    private async Task<(List<AuditEventDocument> Items, Int64 Total)> PageAsync(
        FilterDefinition<AuditEventDocument> filter, Int32 skip, Int32 limit, CancellationToken cancellationToken)
    {
        Task<List<AuditEventDocument>> items = Collection.Find(filter).Sort(NewestFirst).Skip(skip).Limit(limit).ToListAsync(cancellationToken);
        Task<Int64> total = Collection.CountDocumentsAsync(filter, cancellationToken: cancellationToken);
        await Task.WhenAll(items, total);
        return (await items, await total);
    }
}
