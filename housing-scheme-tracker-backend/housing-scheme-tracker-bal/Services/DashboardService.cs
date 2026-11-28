using Common.Contracts.Schemes;
using Common.Enums;
using housing_scheme_tracker_bal.Abstractions;
using housing_scheme_tracker_dal.Stores;

namespace housing_scheme_tracker_bal.Services;

/// <summary>
/// The Dashboard (FSD §5.3, §10.6, BRD FR-6.1 to FR-6.4): headline figures and tenure mix for active
/// schemes, and homes and GDV by status for every status except Dropped (BRD FR-5.11). The totals come
/// from the same aggregation and rules as the pipeline, so the two can never disagree.
/// </summary>
public sealed class DashboardService(SchemeStore schemes, ICurrentUser currentUser)
{
    /// <summary>Every status except Dropped, in lifecycle order.</summary>
    public static IReadOnlyList<SchemeStatus> ChartStatuses { get; } =
        SchemeStatusExtensions.All.Where(status => status != SchemeStatus.Dropped).ToList();

    public async Task<DashboardResponse> GetAsync(CancellationToken cancellationToken = default)
    {
        List<StatusTotalsRow> rows = await schemes.TotalsByStatusAsync(currentUser.OrganisationId, ChartStatuses, cancellationToken: cancellationToken);
        return Build(rows);
    }

    internal static DashboardResponse Build(IReadOnlyList<StatusTotalsRow> rows)
    {
        PipelineSummaryResponse active = SchemeService.Summarise(SchemeStatusExtensions.Active, rows);
        PipelineSummaryResponse charted = SchemeService.Summarise(ChartStatuses, rows);
        TotalsResponse totals = active.Totals;

        return new DashboardResponse(
            new DashboardHeadlineResponse(
                active.SchemeCount,
                totals.TotalHomes,
                totals.TotalGdv,
                totals.AffordableHomes,
                totals.AffordablePercentHomes,
                totals.AffordablePercentValue),
            charted.ByStatus,
            new TenureMixResponse(
                Share(totals.ByTenure.SocialRent),
                Share(totals.ByTenure.AffordableRent),
                Share(totals.ByTenure.SharedOwnership),
                Share(totals.ByTenure.MarketSale)));

        TenureShareResponse Share(TenureTotalResponse tenure) => new(
            tenure.Homes,
            totals.TotalHomes == 0
                ? null
                : Math.Round(tenure.Homes / (Decimal)totals.TotalHomes * 100m, 4, MidpointRounding.AwayFromZero));
    }
}
