using housing_scheme_tracker_dal.Documents;
using MongoDB.Driver;

namespace housing_scheme_tracker_dal.Stores;

/// <summary>
/// Audit events (FSD §3.7). Insert-only: there are deliberately no update or delete methods (BRD FR-7.4).
/// Events are written in the same transaction as the change they record (TSD §4.5).
/// </summary>
public sealed class AuditEventStore(Dal dal)
{
    private IMongoCollection<AuditEventDocument> Collection =>
        dal.Collection<AuditEventDocument>(Collections.AuditEvents);

    public Task InsertAsync(IClientSessionHandle session, AuditEventDocument auditEvent, CancellationToken cancellationToken = default) =>
        Collection.InsertOneAsync(session, auditEvent, cancellationToken: cancellationToken);
}
