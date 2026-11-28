namespace Common.Constants;

/// <summary>
/// Field limits for schemes (FSD §3.4, §3.5, §13 S-1).
/// </summary>
public static class SchemeLimits
{
    public const Int32 NameMaxLength = 150;
    public const Int32 AddressLineMaxLength = 100;
    public const Int32 TownMaxLength = 60;

    public const Int32 MinHomes = 0;
    public const Int32 MaxHomes = 10_000;

    public const Decimal MinAverageValue = 0m;
    public const Decimal MaxAverageValue = 10_000_000m;

    /// <summary>Money is held to 2 decimal places.</summary>
    public const Int32 MoneyDecimalPlaces = 2;

    /// <summary>Percentages are held to 4 decimal places and shown to 1 (FSD §4.2, TSD §7.1).</summary>
    public const Int32 PercentDecimalPlaces = 4;
}
