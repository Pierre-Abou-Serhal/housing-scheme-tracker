using Common.Contracts.Schemes;
using Common.Enums;

namespace Common.Contracts.Audit;

// History and audit shapes (FSD §10.5, §10.8). The trace identifier is stored on each event but never sent.

/// <summary>One changed field. Values are stored as text: codes for statuses and roles, money with 2 decimal places.</summary>
public sealed record AuditChangeResponse(String Field, String? OldValue, String? NewValue);

/// <summary>Who made a change. <see cref="Id"/> is null for the platform operator.</summary>
public sealed record AuditActorResponse(Guid? Id, String Name);

/// <summary>One audit event (FSD §3.7). The entity's name is as it was at the time of the event.</summary>
public sealed record AuditEventResponse(
    Guid Id,
    DateTimeOffset OccurredAt,
    AuditActorResponse Actor,
    AuditEntityType EntityType,
    Guid EntityId,
    String EntityLabel,
    AuditAction Action,
    IReadOnlyList<AuditChangeResponse> Changes,
    String? Comment);

/// <summary>One page of audit events, newest first.</summary>
public sealed record AuditEventPageResponse(
    IReadOnlyList<AuditEventResponse> Items,
    Int32 Page,
    Int32 PageSize,
    Int64 TotalItems,
    Int32 TotalPages);

/// <summary>One row of Audit → Deleted schemes (FSD §5.10).</summary>
public sealed record DeletedSchemeResponse(Guid SchemeId, String Name, DateTimeOffset DeletedAt, AuditActorResponse DeletedBy);

public sealed record DeletedSchemePageResponse(
    IReadOnlyList<DeletedSchemeResponse> Items,
    Int32 Page,
    Int32 PageSize,
    Int64 TotalItems,
    Int32 TotalPages);

/// <summary>A deleted scheme's fields as they were when it was deleted, with its figures recalculated.</summary>
public sealed record DeletedSchemeSnapshotResponse(
    String Name,
    String? AddressLine1,
    String? AddressLine2,
    String? Town,
    String? Postcode,
    SchemeStatus? Status,
    TenuresResponse Tenures,
    MetricsResponse Metrics);

/// <summary>Response of <c>GET /audit/deleted-schemes/{schemeId}</c>: last recorded details and the full history, newest first.</summary>
public sealed record DeletedSchemeDetailResponse(
    Guid SchemeId,
    DateTimeOffset DeletedAt,
    AuditActorResponse DeletedBy,
    DeletedSchemeSnapshotResponse LastKnown,
    IReadOnlyList<AuditEventResponse> History);
