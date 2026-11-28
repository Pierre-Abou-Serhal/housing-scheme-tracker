using Common.Constants;
using Common.Enums;

namespace housing_scheme_tracker_bal.Schemes;

/// <summary>
/// The single source of truth for scheme figures (FSD §4.2, TSD §7.1). Used for API responses, the
/// stored <c>metrics</c> copy, pipeline and dashboard totals, and the CSV export.
/// </summary>
/// <remarks>
/// All arithmetic is exact <see cref="Decimal"/> arithmetic (BRD NFR-7). Money is rounded to 2 decimal
/// places and percentages to 4, half away from zero; screens round further for display.
/// </remarks>
public static class SchemeMetricsCalculator
{
    private const Decimal Hundred = 100m;

    /// <summary>Figures for one scheme.</summary>
    public static SchemeMetrics Calculate(TenureMix mix)
    {
        ArgumentNullException.ThrowIfNull(mix);

        Dictionary<Tenure, TenureTotal> totals = TenureExtensions.All.ToDictionary(
            tenure => tenure,
            tenure =>
            {
                TenureLine line = mix[tenure];

                // When a tenure has no homes its average value is ignored (FSD §3.5).
                Decimal gdv = line.Homes == 0 ? 0m : RoundMoney(line.Homes * line.AverageValue);
                return new TenureTotal(line.Homes, gdv);
            });

        return FromTotals(totals);
    }

    /// <summary>
    /// Figures for a set of schemes: totals are summed, and every percentage and average is worked
    /// out from those sums, never by averaging each scheme's percentage (FSD §4.2, BRD FR-5.12).
    /// </summary>
    public static SchemeMetrics Combine(IEnumerable<SchemeMetrics> schemes)
    {
        ArgumentNullException.ThrowIfNull(schemes);

        Dictionary<Tenure, TenureTotal> totals = TenureExtensions.All.ToDictionary(tenure => tenure, _ => TenureTotal.None);

        foreach (SchemeMetrics scheme in schemes)
        {
            foreach (Tenure tenure in TenureExtensions.All)
            {
                TenureFigures figures = scheme.Tenures[tenure];
                totals[tenure] = totals[tenure].Add(new TenureTotal(figures.Homes, figures.Gdv));
            }
        }

        return FromTotals(totals);
    }

    /// <summary>
    /// Figures from homes and GDV already summed per tenure, for example by a database aggregation
    /// (TSD §4.4). Tenures missing from <paramref name="totals"/> count as zero.
    /// </summary>
    public static SchemeMetrics FromTotals(IReadOnlyDictionary<Tenure, TenureTotal> totals)
    {
        ArgumentNullException.ThrowIfNull(totals);

        Int32 totalHomes = 0;
        Decimal totalGdv = 0m;
        Int32 affordableHomes = 0;
        Decimal affordableGdv = 0m;

        foreach (Tenure tenure in TenureExtensions.All)
        {
            TenureTotal total = totals.GetValueOrDefault(tenure, TenureTotal.None);
            totalHomes += total.Homes;
            totalGdv += total.Gdv;

            if (tenure.IsAffordable())
            {
                affordableHomes += total.Homes;
                affordableGdv += total.Gdv;
            }
        }

        Dictionary<Tenure, TenureFigures> tenures = TenureExtensions.All.ToDictionary(
            tenure => tenure,
            tenure =>
            {
                TenureTotal total = totals.GetValueOrDefault(tenure, TenureTotal.None);
                return new TenureFigures(
                    total.Homes,
                    total.Gdv,
                    Percent(total.Homes, totalHomes),
                    Percent(total.Gdv, totalGdv));
            });

        return new SchemeMetrics(
            tenures,
            totalHomes,
            totalGdv,
            affordableHomes,
            affordableGdv,
            Percent(affordableHomes, totalHomes),
            Percent(affordableGdv, totalGdv),
            totalHomes == 0 ? null : RoundMoney(totalGdv / totalHomes));
    }

    /// <summary><paramref name="part"/> ÷ <paramref name="whole"/> × 100, or <c>null</c> when the whole is zero.</summary>
    private static Decimal? Percent(Decimal part, Decimal whole) =>
        whole == 0m
            ? null
            : Math.Round(part / whole * Hundred, SchemeLimits.PercentDecimalPlaces, MidpointRounding.AwayFromZero);

    private static Decimal RoundMoney(Decimal value) =>
        Math.Round(value, SchemeLimits.MoneyDecimalPlaces, MidpointRounding.AwayFromZero);
}
