using Common.Constants;
using Common.Contracts.Errors;
using Common.Contracts.Schemes;
using Common.Enums;
using Common.Exceptions;
using housing_scheme_tracker_bal.Abstractions;
using housing_scheme_tracker_bal.Schemes;
using housing_scheme_tracker_bal.Validation;
using housing_scheme_tracker_dal;
using housing_scheme_tracker_dal.Documents;
using housing_scheme_tracker_dal.Stores;

namespace housing_scheme_tracker_bal.Services;

/// <summary>Creating, reading and listing schemes (FSD §6.2, §5.4, §10.5).</summary>
public sealed class SchemeService(
    Dal dal,
    SchemeStore schemes,
    AuditEventStore auditEvents,
    AuditService audit,
    ICurrentUser currentUser,
    TimeProvider time)
{
    public const Int32 DefaultPageSize = 50;
    public const Int32 MaxPageSize = 100;

    /// <summary>
    /// Creates a scheme at Appraisal, version 1, in one transaction with its <c>SCHEME_CREATED</c> audit
    /// event (FSD §6.2, BRD FR-7.1). Admins and Editors only.
    /// </summary>
    public async Task<SchemeResponse> CreateAsync(CreateSchemeRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureCanEdit();

        ValidSchemeDetails details = SchemeValidator.Validate(new SchemeInput(
            request.Name,
            request.AddressLine1,
            request.AddressLine2,
            request.Town,
            request.Postcode,
            SchemeMapper.ToInput(request.Tenures)));

        Guid organisationId = currentUser.OrganisationId;
        if (await schemes.NameExistsAsync(organisationId, details.Name, cancellationToken: cancellationToken))
        {
            throw DuplicateName(details.Name);
        }

        DateTime now = time.GetUtcNow().UtcDateTime;
        PersonRefDocument actor = new() { Id = currentUser.UserId, Name = currentUser.Name };
        SchemeMetrics metrics = SchemeMetricsCalculator.Calculate(details.Tenures);

        SchemeDocument scheme = new()
        {
            Id = Guid.NewGuid(),
            OrganisationId = organisationId,
            Name = details.Name,
            AddressLine1 = details.AddressLine1,
            AddressLine2 = details.AddressLine2,
            Town = details.Town,
            Postcode = details.Postcode,
            Status = SchemeStatus.Appraisal,
            Tenures = SchemeMapper.ToDocument(details.Tenures),
            Metrics = SchemeMapper.ToDocument(metrics),
            SearchText = SchemeMapper.SearchText(details.Name, details.AddressLine1, details.AddressLine2, details.Town, details.Postcode),
            Version = 1,
            CreatedAt = now,
            CreatedBy = actor,
            UpdatedAt = now,
            UpdatedBy = actor,
        };

        AuditEventDocument created = audit.Event(
            organisationId,
            currentUser.UserId,
            currentUser.Name,
            AuditEntityType.Scheme,
            scheme.Id,
            scheme.Name,
            AuditAction.SchemeCreated,
            CreatedChanges(scheme));

        try
        {
            await dal.RunInTransactionAsync(async (session, token) =>
            {
                await schemes.InsertAsync(session, scheme, token);
                await auditEvents.InsertAsync(session, created, token);
                return true;
            }, cancellationToken);
        }
        catch (Exception exception) when (Dal.IsDuplicateKey(exception, SchemeStore.NameIndex))
        {
            // Another scheme with the same name was saved at the same moment (TSD §4.5).
            throw DuplicateName(details.Name);
        }

        return SchemeMapper.ToResponse(scheme, AllowedTransitions(scheme));
    }

    /// <summary>One scheme of the user's organisation. Another organisation's scheme is "not found" (FSD §4.8).</summary>
    public async Task<SchemeResponse> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        SchemeDocument scheme = await schemes.GetAsync(currentUser.OrganisationId, id, cancellationToken)
                                ?? throw new NotFoundException("This scheme could not be found.");

        return SchemeMapper.ToResponse(scheme, AllowedTransitions(scheme));
    }

    /// <summary>
    /// One page of the pipeline, filtered by status (active statuses by default, BRD FR-4.5), with totals
    /// for every matching scheme: overall and per status (FSD §5.4, BRD FR-4.6, FR-5.9 to FR-5.12).
    /// </summary>
    public async Task<SchemeListResponse> ListAsync(
        IReadOnlyCollection<SchemeStatus>? statuses,
        Int32 page = 1,
        Int32 pageSize = DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > MaxPageSize)
        {
            throw new BadRequestException($"page must be 1 or more, and pageSize between 1 and {MaxPageSize}.");
        }

        // In lifecycle order, without repeats; the active statuses when none are given.
        IReadOnlyList<SchemeStatus> filter = statuses is { Count: > 0 }
            ? SchemeStatusExtensions.All.Where(statuses.Contains).ToList()
            : SchemeStatusExtensions.Active;

        Guid organisationId = currentUser.OrganisationId;
        Task<List<SchemeDocument>> itemsTask = schemes.ListAsync(organisationId, filter, (page - 1) * pageSize, pageSize, cancellationToken);
        Task<Int64> countTask = schemes.CountAsync(organisationId, filter, cancellationToken);
        Task<List<StatusTotalsRow>> totalsTask = schemes.TotalsByStatusAsync(organisationId, filter, cancellationToken);
        await Task.WhenAll(itemsTask, countTask, totalsTask);

        Int64 totalItems = await countTask;
        return new SchemeListResponse(
            (await itemsTask).Select(SchemeMapper.ToSummary).ToList(),
            page,
            pageSize,
            totalItems,
            (Int32)Math.Ceiling(totalItems / (Double)pageSize),
            Summarise(filter, await totalsTask));
    }

    /// <summary>
    /// The totals panel: one row per status in the filter (zero rows included), and overall totals worked
    /// out from the summed homes and GDV (FSD §4.2).
    /// </summary>
    internal static PipelineSummaryResponse Summarise(IReadOnlyList<SchemeStatus> filter, IReadOnlyList<StatusTotalsRow> rows)
    {
        Dictionary<SchemeStatus, StatusTotalsRow> byStatus = rows.ToDictionary(row => row.Status);
        Dictionary<Tenure, TenureTotal> overall = TenureExtensions.All.ToDictionary(tenure => tenure, _ => TenureTotal.None);
        List<StatusTotalsResponse> statusRows = [];
        Int32 schemeCount = 0;

        foreach (SchemeStatus status in filter)
        {
            Dictionary<Tenure, TenureTotal> totals = TenureExtensions.All.ToDictionary(tenure => tenure, _ => TenureTotal.None);
            Int32 count = 0;

            if (byStatus.TryGetValue(status, out StatusTotalsRow? row))
            {
                count = row.SchemeCount;
                foreach (Tenure tenure in TenureExtensions.All)
                {
                    (Int32 homes, Decimal gdv) = row.ByTenure[tenure];
                    totals[tenure] = new TenureTotal(homes, gdv);
                    overall[tenure] = overall[tenure].Add(totals[tenure]);
                }
            }

            schemeCount += count;
            SchemeMetrics metrics = SchemeMetricsCalculator.FromTotals(totals);
            statusRows.Add(new StatusTotalsResponse(status, count, metrics.TotalHomes, metrics.TotalGdv, SchemeMapper.ToTenureTotals(metrics)));
        }

        return new PipelineSummaryResponse(
            schemeCount,
            SchemeMapper.ToTotals(SchemeMetricsCalculator.FromTotals(overall)),
            statusRows);
    }

    /// <summary>Every field's starting value, for the <c>SCHEME_CREATED</c> event (FSD §3.7).</summary>
    internal static List<(String Field, String? OldValue, String? NewValue)> CreatedChanges(SchemeDocument scheme)
    {
        List<(String, String?, String?)> changes =
        [
            ("name", null, scheme.Name),
            ("addressLine1", null, scheme.AddressLine1),
            ("addressLine2", null, scheme.AddressLine2),
            ("town", null, scheme.Town),
            ("postcode", null, scheme.Postcode),
            ("status", null, "APPRAISAL"),
        ];

        TenureMix mix = SchemeMapper.ToMix(scheme.Tenures);
        foreach (Tenure tenure in TenureExtensions.All)
        {
            changes.Add(($"tenures.{tenure.ApiKey()}.homes", null, SchemeMapper.AuditValue(mix[tenure].Homes)));
            changes.Add(($"tenures.{tenure.ApiKey()}.averageValue", null, SchemeMapper.AuditValue(mix[tenure].AverageValue)));
        }

        return changes;
    }

    /// <summary>Status changes arrive with the next feature; until then none are offered.</summary>
    private static IReadOnlyList<SchemeStatus> AllowedTransitions(SchemeDocument scheme) => [];

    /// <summary>Admins and Editors may change schemes (FSD §9). Checked here as well as by the API's policy.</summary>
    private void EnsureCanEdit()
    {
        if (currentUser.Role is not (Role.Admin or Role.Editor))
        {
            throw new ForbiddenException();
        }
    }

    private static DuplicateNameException DuplicateName(String name)
    {
        String message = $"A scheme called \"{name}\" already exists.";
        return new DuplicateNameException(message, [new FieldError(SchemeValidator.NameField, ValidationRules.NameNotUnique, message)]);
    }
}
