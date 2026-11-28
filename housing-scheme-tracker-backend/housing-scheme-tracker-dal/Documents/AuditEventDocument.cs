using Common.Enums;
using MongoDB.Bson.Serialization.Attributes;

namespace housing_scheme_tracker_dal.Documents;

/// <summary>One recorded change (FSD §3.7). Insert-only.</summary>
public sealed class AuditEventDocument
{
    [BsonId]
    public Guid Id { get; set; }

    public Guid OrganisationId { get; set; }

    public DateTime OccurredAt { get; set; }

    /// <summary>The user who made the change; <c>null</c> for the platform operator.</summary>
    public Guid? ActorUserId { get; set; }

    /// <summary>Copied at the time, so it stays correct if the user is renamed or removed.</summary>
    public String ActorName { get; set; } = String.Empty;

    public AuditEntityType EntityType { get; set; }

    public Guid EntityId { get; set; }

    /// <summary>Scheme or user name at the time of the event.</summary>
    public String EntityLabel { get; set; } = String.Empty;

    public AuditAction Action { get; set; }

    public List<AuditChangeDocument> Changes { get; set; } = [];

    public String? Comment { get; set; }

    /// <summary>Trace identifier of the request that caused the event (FSD §10.1.1).</summary>
    public String TraceId { get; set; } = String.Empty;
}

public sealed class AuditChangeDocument
{
    public String Field { get; set; } = String.Empty;

    public String? OldValue { get; set; }

    public String? NewValue { get; set; }
}
