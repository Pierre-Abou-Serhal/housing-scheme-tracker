using System.Text.RegularExpressions;

namespace housing_scheme_tracker_bal.Validation;

/// <summary>
/// UK postcode format check and normalisation (FSD §3.4, rule V-08). This checks the format only,
/// not that the postcode exists.
/// </summary>
public static partial class Postcode
{
    private const String GirobankPostcode = "GIR0AA";

    /// <summary>
    /// Returns the postcode in standard form (upper case, one space before the last three characters,
    /// for example <c>SW1A 1AA</c>), or <c>null</c> if it is not a valid UK postcode format.
    /// Case and spaces in the input are ignored.
    /// </summary>
    public static String? Normalise(String? value)
    {
        if (String.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        String compact = WhitespacePattern().Replace(value, String.Empty).ToUpperInvariant();

        if (compact != GirobankPostcode && !CompactPattern().IsMatch(compact))
        {
            return null;
        }

        return $"{compact[..^3]} {compact[^3..]}";
    }

    /// <summary>
    /// FSD V-08, <c>^[A-Z]{1,2}[0-9][A-Z0-9]? ?[0-9][A-Z]{2}$</c>, applied to the postcode with spaces removed.
    /// </summary>
    [GeneratedRegex("^[A-Z]{1,2}[0-9][A-Z0-9]?[0-9][A-Z]{2}$", RegexOptions.CultureInvariant)]
    private static partial Regex CompactPattern();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespacePattern();
}
