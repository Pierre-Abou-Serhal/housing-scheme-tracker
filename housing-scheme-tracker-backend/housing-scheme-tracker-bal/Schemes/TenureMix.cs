using Common.Enums;

namespace housing_scheme_tracker_bal.Schemes;

/// <summary>
/// One tenure line of a scheme: number of homes and average value of one home in GBP (FSD §3.5).
/// </summary>
public sealed record TenureLine(Int32 Homes, Decimal AverageValue)
{
    public static TenureLine None { get; } = new(0, 0m);
}

/// <summary>
/// A scheme's mix of homes: exactly one line per tenure (FSD §3.5).
/// </summary>
public sealed record TenureMix(
    TenureLine SocialRent,
    TenureLine AffordableRent,
    TenureLine SharedOwnership,
    TenureLine MarketSale)
{
    public static TenureMix Empty { get; } = new(TenureLine.None, TenureLine.None, TenureLine.None, TenureLine.None);

    public TenureLine this[Tenure tenure] => tenure switch
    {
        Tenure.SocialRent => SocialRent,
        Tenure.AffordableRent => AffordableRent,
        Tenure.SharedOwnership => SharedOwnership,
        Tenure.MarketSale => MarketSale,
        _ => throw new ArgumentOutOfRangeException(nameof(tenure), tenure, null),
    };
}

/// <summary>
/// Summed homes and GDV for one tenure, across one or more schemes.
/// </summary>
public sealed record TenureTotal(Int32 Homes, Decimal Gdv)
{
    public static TenureTotal None { get; } = new(0, 0m);

    public TenureTotal Add(TenureTotal other) => new(Homes + other.Homes, Gdv + other.Gdv);
}
