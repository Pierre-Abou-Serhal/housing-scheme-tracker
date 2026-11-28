using Common.Enums;

namespace housing_scheme_tracker_bal.Schemes;

/// <summary>
/// Figures for one tenure (FSD §4.2). Shares are <c>null</c> when they cannot be worked out.
/// </summary>
public sealed record TenureFigures(
    Int32 Homes,
    Decimal Gdv,
    Decimal? ShareOfHomes,
    Decimal? ShareOfGdv);

/// <summary>
/// Calculated figures for one scheme or for a set of schemes (FSD §4.2).
/// Values that cannot be worked out (a division by zero) are <c>null</c>: shown as "–" on screen,
/// <c>null</c> in the API and empty in CSV files.
/// </summary>
public sealed record SchemeMetrics(
    IReadOnlyDictionary<Tenure, TenureFigures> Tenures,
    Int32 TotalHomes,
    Decimal TotalGdv,
    Int32 AffordableHomes,
    Decimal AffordableGdv,
    Decimal? AffordablePercentHomes,
    Decimal? AffordablePercentValue,
    Decimal? BlendedAverageValue)
{
    /// <summary>The summed homes and GDV per tenure, for adding sets of schemes together.</summary>
    public IReadOnlyDictionary<Tenure, TenureTotal> TenureTotals =>
        Tenures.ToDictionary(pair => pair.Key, pair => new TenureTotal(pair.Value.Homes, pair.Value.Gdv));
}
