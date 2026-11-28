using Common.Contracts.Schemes;
using Common.Enums;
using housing_scheme_tracker_bal.Services;
using housing_scheme_tracker_dal.Stores;
using Shouldly;

namespace housing_scheme_tracker_bal_tests;

public sealed class DashboardServiceTests
{
    private static StatusTotalsRow Row(SchemeStatus status, Int32 count, Int32 social, Int32 market, Decimal gdv) =>
        new(status, count, new Dictionary<Tenure, (Int32, Decimal)>
        {
            [Tenure.SocialRent] = (social, social * 100_000m),
            [Tenure.AffordableRent] = (0, 0m),
            [Tenure.SharedOwnership] = (0, 0m),
            [Tenure.MarketSale] = (market, gdv - social * 100_000m),
        });

    [Fact]
    public void Headline_and_tenure_mix_cover_active_schemes_only()
    {
        DashboardResponse dashboard = DashboardService.Build(
        [
            Row(SchemeStatus.Planning, 2, social: 30, market: 70, gdv: 20_000_000m),
            Row(SchemeStatus.OnHold, 1, social: 0, market: 100, gdv: 25_000_000m),
            Row(SchemeStatus.Complete, 4, social: 500, market: 500, gdv: 300_000_000m),
        ]);

        dashboard.Headline.ActiveSchemes.ShouldBe(3);
        dashboard.Headline.TotalHomes.ShouldBe(200);
        dashboard.Headline.TotalGdv.ShouldBe(45_000_000m);
        dashboard.Headline.AffordableHomes.ShouldBe(30);
        dashboard.Headline.AffordablePercentHomes.ShouldBe(15m);
        dashboard.TenureMix.SocialRent.Homes.ShouldBe(30);
        dashboard.TenureMix.SocialRent.ShareOfHomes.ShouldBe(15m);
        dashboard.TenureMix.MarketSale.ShareOfHomes.ShouldBe(85m);
    }

    [Fact]
    public void Charts_cover_every_status_except_Dropped_in_lifecycle_order_including_empty_ones()
    {
        DashboardResponse dashboard = DashboardService.Build([Row(SchemeStatus.Complete, 1, 10, 0, 1_000_000m)]);

        dashboard.ByStatus.Select(row => row.Status).ShouldBe(
        [
            SchemeStatus.Appraisal, SchemeStatus.Planning, SchemeStatus.OnSite, SchemeStatus.OnHold, SchemeStatus.Complete,
        ]);
        dashboard.ByStatus.Single(row => row.Status == SchemeStatus.Complete).TotalHomes.ShouldBe(10);
        dashboard.ByStatus.Single(row => row.Status == SchemeStatus.Appraisal).SchemeCount.ShouldBe(0);
    }

    [Fact]
    public void With_no_schemes_the_figures_are_zero_and_shares_undefined()
    {
        DashboardResponse dashboard = DashboardService.Build([]);

        dashboard.Headline.ActiveSchemes.ShouldBe(0);
        dashboard.Headline.AffordablePercentHomes.ShouldBeNull();
        dashboard.TenureMix.MarketSale.ShareOfHomes.ShouldBeNull();
    }
}
