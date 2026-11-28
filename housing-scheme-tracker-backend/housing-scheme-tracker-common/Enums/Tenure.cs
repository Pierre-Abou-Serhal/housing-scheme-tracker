namespace Common.Enums;

/// <summary>
/// Housing tenures (BRD §6.2, FSD §3.5). Every scheme has exactly one line of each.
/// </summary>
public enum Tenure
{
    SocialRent,
    AffordableRent,
    SharedOwnership,
    MarketSale,
}

public static class TenureExtensions
{
    /// <summary>All tenures, in the order they are shown everywhere.</summary>
    public static IReadOnlyList<Tenure> All { get; } =
        [Tenure.SocialRent, Tenure.AffordableRent, Tenure.SharedOwnership, Tenure.MarketSale];

    /// <summary>Social rent, affordable rent and shared ownership are affordable; market sale is not (BRD A-2).</summary>
    public static Boolean IsAffordable(this Tenure tenure) => tenure != Tenure.MarketSale;

    /// <summary>Key used in the API and in field names, for example <c>socialRent</c> (FSD §3.5).</summary>
    public static String ApiKey(this Tenure tenure) => tenure switch
    {
        Tenure.SocialRent => "socialRent",
        Tenure.AffordableRent => "affordableRent",
        Tenure.SharedOwnership => "sharedOwnership",
        Tenure.MarketSale => "marketSale",
        _ => throw new ArgumentOutOfRangeException(nameof(tenure), tenure, null),
    };

    /// <summary>Label shown to users, for example "Social rent".</summary>
    public static String Label(this Tenure tenure) => tenure switch
    {
        Tenure.SocialRent => "Social rent",
        Tenure.AffordableRent => "Affordable rent",
        Tenure.SharedOwnership => "Shared ownership",
        Tenure.MarketSale => "Market sale",
        _ => throw new ArgumentOutOfRangeException(nameof(tenure), tenure, null),
    };
}
