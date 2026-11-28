using Common.Contracts.Schemes;
using Common.Enums;
using housing_scheme_tracker_bal.Schemes;
using housing_scheme_tracker_bal.Services;
using housing_scheme_tracker_dal.Documents;
using housing_scheme_tracker_dal.Stores;
using Shouldly;

namespace housing_scheme_tracker_bal_tests;

public sealed class SchemeServiceTests
{
    private static StatusTotalsRow Row(SchemeStatus status, Int32 count, Int32 socialHomes, Decimal socialGdv, Int32 marketHomes, Decimal marketGdv) =>
        new(status, count, new Dictionary<Tenure, (Int32, Decimal)>
        {
            [Tenure.SocialRent] = (socialHomes, socialGdv),
            [Tenure.AffordableRent] = (0, 0m),
            [Tenure.SharedOwnership] = (0, 0m),
            [Tenure.MarketSale] = (marketHomes, marketGdv),
        });

    [Fact]
    public void Summary_has_a_row_for_every_status_in_the_filter_in_lifecycle_order()
    {
        PipelineSummaryResponse summary = SchemeService.Summarise(
            SchemeStatusExtensions.Active,
            [Row(SchemeStatus.OnSite, 2, 10, 1_000_000m, 30, 9_000_000m)]);

        summary.ByStatus.Select(r => r.Status).ShouldBe(SchemeStatusExtensions.Active);
        summary.ByStatus.Single(r => r.Status == SchemeStatus.Appraisal).SchemeCount.ShouldBe(0);
        summary.ByStatus.Single(r => r.Status == SchemeStatus.OnSite).TotalHomes.ShouldBe(40);
    }

    [Fact]
    public void Summary_totals_are_sums_and_percentages_come_from_the_sums()
    {
        PipelineSummaryResponse summary = SchemeService.Summarise(
            [SchemeStatus.Appraisal, SchemeStatus.Planning],
            [
                Row(SchemeStatus.Appraisal, 1, 1, 100_000m, 0, 0m),        // 100% affordable on its own
                Row(SchemeStatus.Planning, 3, 0, 0m, 99, 29_700_000m),     // 0% affordable on its own
            ]);

        summary.SchemeCount.ShouldBe(4);
        summary.Totals.TotalHomes.ShouldBe(100);
        summary.Totals.AffordableHomes.ShouldBe(1);
        summary.Totals.AffordablePercentHomes.ShouldBe(1m);                 // not the 50% an average would give
        summary.Totals.TotalGdv.ShouldBe(29_800_000m);
        summary.Totals.ByTenure.MarketSale.Homes.ShouldBe(99);
    }

    [Fact]
    public void Summary_of_nothing_has_zero_totals_and_undefined_percentages()
    {
        PipelineSummaryResponse summary = SchemeService.Summarise(SchemeStatusExtensions.Active, []);

        summary.SchemeCount.ShouldBe(0);
        summary.Totals.TotalHomes.ShouldBe(0);
        summary.Totals.AffordablePercentHomes.ShouldBeNull();
        summary.Totals.AffordablePercentValue.ShouldBeNull();
    }

    [Fact]
    public void Created_event_records_every_starting_value()
    {
        SchemeDocument scheme = new()
        {
            Name = "Riverside Quarter",
            AddressLine1 = "12 Wharf Road",
            Postcode = "LS1 4AP",
            Tenures = new SchemeTenuresDocument
            {
                SocialRent = new TenureLineDocument { Homes = 20, AverageValue = 150_000m },
            },
        };

        var changes = SchemeService.CreatedChanges(scheme);

        changes.ShouldContain(("name", null, "Riverside Quarter"));
        changes.ShouldContain(("status", null, "APPRAISAL"));
        changes.ShouldContain(("tenures.socialRent.homes", null, "20"));
        changes.ShouldContain(("tenures.socialRent.averageValue", null, "150000.00"));
        changes.ShouldContain(("tenures.marketSale.homes", null, "0"));
        changes.Count.ShouldBe(6 + 8);
    }

    [Fact]
    public void Search_text_holds_name_address_and_postcode_with_and_without_its_space()
    {
        String text = SchemeMapper.SearchText("Riverside Quarter", "12 Wharf Road", null, "Leeds", "LS1 4AP");

        text.ShouldBe("riverside quarter|12 wharf road|leeds|ls14ap|ls1 4ap");
    }
}
