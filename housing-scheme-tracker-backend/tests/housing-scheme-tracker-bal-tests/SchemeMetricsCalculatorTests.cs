using Common.Enums;
using housing_scheme_tracker_bal.Schemes;
using Shouldly;

namespace housing_scheme_tracker_bal_tests;

public sealed class SchemeMetricsCalculatorTests
{
    /// <summary>The worked example in BRD §10.</summary>
    private static readonly TenureMix WorkedExample = new(
        SocialRent: new TenureLine(20, 150_000m),
        AffordableRent: new TenureLine(10, 180_000m),
        SharedOwnership: new TenureLine(15, 250_000m),
        MarketSale: new TenureLine(55, 320_000m));

    [Fact]
    public void Worked_example_matches_the_BRD()
    {
        SchemeMetrics metrics = SchemeMetricsCalculator.Calculate(WorkedExample);

        metrics.TotalHomes.ShouldBe(100);
        metrics.Tenures[Tenure.SocialRent].Gdv.ShouldBe(3_000_000m);
        metrics.Tenures[Tenure.AffordableRent].Gdv.ShouldBe(1_800_000m);
        metrics.Tenures[Tenure.SharedOwnership].Gdv.ShouldBe(3_750_000m);
        metrics.Tenures[Tenure.MarketSale].Gdv.ShouldBe(17_600_000m);
        metrics.TotalGdv.ShouldBe(26_150_000m);
        metrics.AffordableHomes.ShouldBe(45);
        metrics.AffordableGdv.ShouldBe(8_550_000m);
        metrics.AffordablePercentHomes.ShouldBe(45.0000m);
        metrics.AffordablePercentValue.ShouldBe(32.6960m);
        metrics.BlendedAverageValue.ShouldBe(261_500m);
    }

    [Fact]
    public void Tenure_shares_match_the_FSD_example_and_add_up_to_100()
    {
        SchemeMetrics metrics = SchemeMetricsCalculator.Calculate(WorkedExample);

        metrics.Tenures[Tenure.SocialRent].ShareOfHomes.ShouldBe(20.0000m);
        metrics.Tenures[Tenure.SocialRent].ShareOfGdv.ShouldBe(11.4723m);
        metrics.Tenures[Tenure.AffordableRent].ShareOfGdv.ShouldBe(6.8834m);
        metrics.Tenures[Tenure.SharedOwnership].ShareOfGdv.ShouldBe(14.3403m);
        metrics.Tenures[Tenure.MarketSale].ShareOfGdv.ShouldBe(67.3040m);

        metrics.Tenures.Values.Sum(t => t.ShareOfHomes!.Value).ShouldBe(100m);
        metrics.Tenures.Values.Sum(t => t.ShareOfGdv!.Value).ShouldBe(100m);
    }

    [Fact]
    public void A_scheme_with_no_homes_has_undefined_percentages_and_average()
    {
        SchemeMetrics metrics = SchemeMetricsCalculator.Calculate(TenureMix.Empty);

        metrics.TotalHomes.ShouldBe(0);
        metrics.TotalGdv.ShouldBe(0m);
        metrics.AffordablePercentHomes.ShouldBeNull();
        metrics.AffordablePercentValue.ShouldBeNull();
        metrics.BlendedAverageValue.ShouldBeNull();
        metrics.Tenures.Values.ShouldAllBe(t => t.ShareOfHomes == null && t.ShareOfGdv == null);
    }

    [Fact]
    public void Homes_with_zero_value_give_percent_by_homes_but_not_by_value()
    {
        // Possible only through a combination of schemes; a single scheme needs a value > 0 (V-11).
        SchemeMetrics metrics = SchemeMetricsCalculator.FromTotals(new Dictionary<Tenure, TenureTotal>
        {
            [Tenure.SocialRent] = new(10, 0m),
        });

        metrics.AffordablePercentHomes.ShouldBe(100m);
        metrics.AffordablePercentValue.ShouldBeNull();
        metrics.BlendedAverageValue.ShouldBe(0m);
    }

    [Fact]
    public void Average_value_is_ignored_when_a_tenure_has_no_homes()
    {
        TenureMix mix = TenureMix.Empty with { MarketSale = new TenureLine(0, 999_999m) };

        SchemeMetrics metrics = SchemeMetricsCalculator.Calculate(mix);

        metrics.TotalGdv.ShouldBe(0m);
    }

    [Fact]
    public void Market_sale_only_scheme_is_0_percent_affordable()
    {
        TenureMix mix = TenureMix.Empty with { MarketSale = new TenureLine(12, 300_000m) };

        SchemeMetrics metrics = SchemeMetricsCalculator.Calculate(mix);

        metrics.AffordableHomes.ShouldBe(0);
        metrics.AffordablePercentHomes.ShouldBe(0m);
        metrics.AffordablePercentValue.ShouldBe(0m);
    }

    [Fact]
    public void Percentages_round_half_away_from_zero_to_4_places()
    {
        // 1 of 3 homes affordable = 33.33333…%; 2 of 3 = 66.66666…%.
        TenureMix oneThird = TenureMix.Empty with
        {
            SocialRent = new TenureLine(1, 100m),
            MarketSale = new TenureLine(2, 100m),
        };
        TenureMix twoThirds = TenureMix.Empty with
        {
            SocialRent = new TenureLine(2, 100m),
            MarketSale = new TenureLine(1, 100m),
        };

        SchemeMetricsCalculator.Calculate(oneThird).AffordablePercentHomes.ShouldBe(33.3333m);
        SchemeMetricsCalculator.Calculate(twoThirds).AffordablePercentHomes.ShouldBe(66.6667m);

        // Exactly halfway at the 5th decimal place: 1 of 3,200 homes = 0.03125% rounds up to 0.0313.
        SchemeMetricsCalculator.FromTotals(new Dictionary<Tenure, TenureTotal>
        {
            [Tenure.SocialRent] = new(1, 1m),
            [Tenure.MarketSale] = new(3_199, 1m),
        }).AffordablePercentHomes.ShouldBe(0.0313m);
    }

    [Fact]
    public void Money_is_exact_with_pence()
    {
        TenureMix mix = TenureMix.Empty with
        {
            SocialRent = new TenureLine(3, 0.10m),
            AffordableRent = new TenureLine(3, 0.20m),
        };

        SchemeMetrics metrics = SchemeMetricsCalculator.Calculate(mix);

        // With binary floating point, 0.1 × 3 + 0.2 × 3 is not exactly 0.9.
        metrics.TotalGdv.ShouldBe(0.90m);
        metrics.BlendedAverageValue.ShouldBe(0.15m);
    }

    [Fact]
    public void Largest_allowed_scheme_does_not_overflow()
    {
        TenureLine largest = new(10_000, 10_000_000m);
        TenureMix mix = new(largest, largest, largest, largest);

        SchemeMetrics metrics = SchemeMetricsCalculator.Calculate(mix);

        metrics.TotalHomes.ShouldBe(40_000);
        metrics.TotalGdv.ShouldBe(400_000_000_000m);
    }

    [Fact]
    public void Combined_percentages_come_from_sums_not_from_averaging_each_scheme()
    {
        // Scheme A: 1 of 1 home affordable (100%). Scheme B: 0 of 99 homes affordable (0%).
        // Averaging the two percentages would give 50%; the correct figure is 1 of 100 = 1%.
        SchemeMetrics a = SchemeMetricsCalculator.Calculate(TenureMix.Empty with { SocialRent = new TenureLine(1, 100_000m) });
        SchemeMetrics b = SchemeMetricsCalculator.Calculate(TenureMix.Empty with { MarketSale = new TenureLine(99, 100_000m) });

        SchemeMetrics combined = SchemeMetricsCalculator.Combine([a, b]);

        combined.TotalHomes.ShouldBe(100);
        combined.AffordableHomes.ShouldBe(1);
        combined.AffordablePercentHomes.ShouldBe(1m);
        combined.TotalGdv.ShouldBe(10_000_000m);
        combined.Tenures[Tenure.MarketSale].Homes.ShouldBe(99);
    }

    [Fact]
    public void Combining_no_schemes_gives_zero_totals_and_undefined_percentages()
    {
        SchemeMetrics combined = SchemeMetricsCalculator.Combine([]);

        combined.TotalHomes.ShouldBe(0);
        combined.AffordablePercentHomes.ShouldBeNull();
    }

    [Fact]
    public void Combining_the_totals_of_a_scheme_gives_the_same_figures()
    {
        SchemeMetrics single = SchemeMetricsCalculator.Calculate(WorkedExample);

        SchemeMetrics fromTotals = SchemeMetricsCalculator.FromTotals(single.TenureTotals);

        fromTotals.ShouldBeEquivalentTo(single);
    }
}
