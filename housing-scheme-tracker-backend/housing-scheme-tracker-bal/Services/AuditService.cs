using Common.Enums;
using housing_scheme_tracker_bal.Abstractions;
using housing_scheme_tracker_dal.Documents;

namespace housing_scheme_tracker_bal.Services;

/// <summary>
/// Builds audit events (FSD §3.7) with the time and the request's trace identifier. Callers insert them
/// in the same transaction as the change they record.
/// </summary>
public sealed class AuditService(TimeProvider time, IRequestContext request)
{
    public const String OperatorName = "Platform operator";

    public AuditEventDocument Event(
        Guid organisationId,
        Guid? actorUserId,
        String actorName,
        AuditEntityType entityType,
        Guid entityId,
        String entityLabel,
        AuditAction action,
        IEnumerable<(String Field, String? OldValue, String? NewValue)>? changes = null,
        String? comment = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            OrganisationId = organisationId,
            OccurredAt = time.GetUtcNow().UtcDateTime,
            ActorUserId = actorUserId,
            ActorName = actorName,
            EntityType = entityType,
            EntityId = entityId,
            EntityLabel = entityLabel,
            Action = action,
            Changes = (changes ?? [])
                .Select(change => new AuditChangeDocument
                {
                    Field = change.Field,
                    OldValue = change.OldValue,
                    NewValue = change.NewValue,
                })
                .ToList(),
            Comment = comment,
            TraceId = request.TraceId,
        };
}
