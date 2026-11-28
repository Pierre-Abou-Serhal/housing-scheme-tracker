using System.Globalization;
using Common.Contracts.Audit;
using Common.Enums;
using Common.Exceptions;
using housing_scheme_tracker_bal.Abstractions;
using housing_scheme_tracker_bal.Schemes;
using housing_scheme_tracker_dal.Documents;
using housing_scheme_tracker_dal.Stores;

namespace housing_scheme_tracker_bal.Services;

/// <summary>
/// The change history (FSD §3.7, §5.5, §5.10). Builds audit events with the time and the request's trace
/// identifier; callers insert them in the same transaction as the change they record. Also reads them back:
/// a scheme's History tab, and the Admin Audit screen (deleted schemes and user activity).
/// </summary>
public sealed class AuditService(
    TimeProvider time,
    IRequestContext request,
    AuditEventStore auditEvents,
    SchemeStore schemes,
    ICurrentUser currentUser)
{
    public const String OperatorName = "Platform operator";
    public const Int32 DefaultPageSize = 25;
    public const Int32 MaxPageSize = 100;

    /// <summary>The actions shown under Audit → User activity (FSD §5.10).</summary>
    public static IReadOnlyList<AuditAction> UserActions { get; } =
    [
        AuditAction.UserAdded,
        AuditAction.RoleChanged,
        AuditAction.UserRemoved,
        AuditAction.UserRestored,
        AuditAction.PasswordReset,
    ];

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

    /// <summary>
    /// A scheme's History tab (FSD §5.5, §10.5): its events, newest first. All roles. A scheme that does not
    /// exist, has been deleted, or belongs to another organisation is "not found" (FSD §4.8).
    /// </summary>
    public async Task<AuditEventPageResponse> SchemeHistoryAsync(
        Guid schemeId, Int32 page = 1, Int32 pageSize = DefaultPageSize, CancellationToken cancellationToken = default)
    {
        CheckPaging(page, pageSize);
        Guid organisationId = currentUser.OrganisationId;
        if (await schemes.GetAsync(organisationId, schemeId, cancellationToken) is null)
        {
            throw SchemeNotFound();
        }

        (List<AuditEventDocument> items, Int64 total) = await auditEvents.ListForEntityAsync(
            organisationId, AuditEntityType.Scheme, schemeId, (page - 1) * pageSize, pageSize, cancellationToken);

        return new AuditEventPageResponse(items.Select(ToResponse).ToList(), page, pageSize, total, TotalPages(total, pageSize));
    }

    /// <summary>Audit → Deleted schemes (FSD §5.10, §10.8): newest deletion first. Admins only.</summary>
    public async Task<DeletedSchemePageResponse> DeletedSchemesAsync(
        Int32 page = 1, Int32 pageSize = DefaultPageSize, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        CheckPaging(page, pageSize);
        (List<AuditEventDocument> items, Int64 total) = await auditEvents.ListByActionAsync(
            currentUser.OrganisationId, AuditEntityType.Scheme, [AuditAction.SchemeDeleted], (page - 1) * pageSize, pageSize,
            cancellationToken);

        return new DeletedSchemePageResponse(
            items.Select(e => new DeletedSchemeResponse(e.EntityId, e.EntityLabel, Utc(e.OccurredAt), Actor(e))).ToList(),
            page,
            pageSize,
            total,
            TotalPages(total, pageSize));
    }

    /// <summary>
    /// One deleted scheme (FSD §5.10, §10.8): its fields as they were when it was deleted, and its full
    /// history. Admins only. A scheme that was not deleted, or belongs to another organisation, is "not found".
    /// </summary>
    public async Task<DeletedSchemeDetailResponse> DeletedSchemeAsync(Guid schemeId, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        Guid organisationId = currentUser.OrganisationId;
        AuditEventDocument deleted = await auditEvents.FindLatestAsync(
                                         organisationId, AuditEntityType.Scheme, schemeId, AuditAction.SchemeDeleted, cancellationToken)
                                     ?? throw SchemeNotFound();

        List<AuditEventDocument> history = await auditEvents.ListAllForEntityAsync(
            organisationId, AuditEntityType.Scheme, schemeId, cancellationToken);

        return new DeletedSchemeDetailResponse(
            schemeId,
            Utc(deleted.OccurredAt),
            Actor(deleted),
            LastKnown(deleted),
            history.Select(ToResponse).ToList());
    }

    /// <summary>Audit → User activity (FSD §5.10, §10.8): every user event, newest first. Admins only.</summary>
    public async Task<AuditEventPageResponse> UserActivityAsync(
        Int32 page = 1, Int32 pageSize = DefaultPageSize, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        CheckPaging(page, pageSize);
        (List<AuditEventDocument> items, Int64 total) = await auditEvents.ListByActionAsync(
            currentUser.OrganisationId, AuditEntityType.User, UserActions, (page - 1) * pageSize, pageSize, cancellationToken);

        return new AuditEventPageResponse(items.Select(ToResponse).ToList(), page, pageSize, total, TotalPages(total, pageSize));
    }

    /// <summary>
    /// Rebuilds a deleted scheme from its <c>SCHEME_DELETED</c> event, which holds every field's final value as
    /// the old value (FSD §3.7). The figures are recalculated from the tenure lines, as for a live scheme.
    /// </summary>
    internal static DeletedSchemeSnapshotResponse LastKnown(AuditEventDocument deleted)
    {
        Dictionary<String, String?> values = deleted.Changes
            .GroupBy(change => change.Field, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last().OldValue, StringComparer.Ordinal);

        String? Value(String field) => values.GetValueOrDefault(field);

        TenureLine Line(Tenure tenure)
        {
            Int32.TryParse(Value($"tenures.{tenure.ApiKey()}.homes"), NumberStyles.Integer, CultureInfo.InvariantCulture, out Int32 homes);
            Decimal.TryParse(Value($"tenures.{tenure.ApiKey()}.averageValue"), NumberStyles.Number, CultureInfo.InvariantCulture, out Decimal average);
            return new TenureLine(homes, average);
        }

        TenureMix mix = new(Line(Tenure.SocialRent), Line(Tenure.AffordableRent), Line(Tenure.SharedOwnership), Line(Tenure.MarketSale));
        SchemeMetrics metrics = SchemeMetricsCalculator.Calculate(mix);

        return new DeletedSchemeSnapshotResponse(
            Value("name") ?? deleted.EntityLabel,
            Value("addressLine1"),
            Value("addressLine2"),
            Value("town"),
            Value("postcode"),
            SchemeStatusExtensions.TryParseCode(Value("status"), out SchemeStatus status) ? status : null,
            SchemeMapper.ToTenures(mix, metrics),
            SchemeMapper.ToResponse(metrics));
    }

    internal static AuditEventResponse ToResponse(AuditEventDocument e) => new(
        e.Id,
        Utc(e.OccurredAt),
        Actor(e),
        e.EntityType,
        e.EntityId,
        e.EntityLabel,
        e.Action,
        e.Changes.Select(change => new AuditChangeResponse(change.Field, change.OldValue, change.NewValue)).ToList(),
        e.Comment);

    private static AuditActorResponse Actor(AuditEventDocument e) => new(e.ActorUserId, e.ActorName);

    private void EnsureAdmin()
    {
        if (currentUser.Role != Role.Admin)
        {
            throw new ForbiddenException();
        }
    }

    private static void CheckPaging(Int32 page, Int32 pageSize)
    {
        if (page < 1 || pageSize is < 1 or > MaxPageSize)
        {
            throw new BadRequestException($"page must be 1 or more, and pageSize between 1 and {MaxPageSize}.");
        }
    }

    private static Int32 TotalPages(Int64 total, Int32 pageSize) => (Int32)Math.Ceiling(total / (Double)pageSize);

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static NotFoundException SchemeNotFound() => new("This scheme could not be found.");
}
