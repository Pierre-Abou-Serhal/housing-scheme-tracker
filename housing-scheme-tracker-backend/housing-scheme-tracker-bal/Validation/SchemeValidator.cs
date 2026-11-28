using Common.Constants;
using Common.Contracts.Errors;
using Common.Enums;
using Common.Exceptions;
using housing_scheme_tracker_bal.Schemes;

namespace housing_scheme_tracker_bal.Validation;

/// <summary>
/// Scheme validation rules V-01, V-02 and V-04 to V-11 (FSD §4.1). Every failing field is reported
/// together. V-03 (name unique within the organisation) needs the database and is checked by the
/// scheme service.
/// </summary>
public static class SchemeValidator
{
    public const String NameField = "name";
    public const String AddressLine1Field = "addressLine1";
    public const String AddressLine2Field = "addressLine2";
    public const String TownField = "town";
    public const String PostcodeField = "postcode";

    public static String HomesField(Tenure tenure) => $"tenures.{tenure.ApiKey()}.homes";

    public static String AverageValueField(Tenure tenure) => $"tenures.{tenure.ApiKey()}.averageValue";

    /// <summary>
    /// Validates <paramref name="input"/> and returns the normalised details.
    /// </summary>
    /// <exception cref="ValidationFailedException">One or more rules failed; every failing field is listed.</exception>
    public static ValidSchemeDetails Validate(SchemeInput input)
    {
        List<FieldError> errors = [];
        ValidSchemeDetails? details = TryValidate(input, errors);

        return details ?? throw new ValidationFailedException(errors);
    }

    /// <summary>
    /// Validates <paramref name="input"/>, adding every failure to <paramref name="errors"/>.
    /// Returns the normalised details, or <c>null</c> if any rule failed.
    /// </summary>
    public static ValidSchemeDetails? TryValidate(SchemeInput input, List<FieldError> errors)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(errors);
        Int32 errorsBefore = errors.Count;

        // ---- Name: V-01, V-02 ----
        String name = input.Name?.Trim() ?? String.Empty;
        if (name.Length == 0)
        {
            errors.Add(new FieldError(NameField, ValidationRules.NameRequired, "Enter a scheme name."));
        }
        else if (name.Length > SchemeLimits.NameMaxLength)
        {
            errors.Add(new FieldError(NameField, ValidationRules.NameTooLong,
                $"Scheme name must be {SchemeLimits.NameMaxLength} characters or fewer."));
        }

        // ---- Address: V-04, V-05, V-06 ----
        String addressLine1 = input.AddressLine1?.Trim() ?? String.Empty;
        if (addressLine1.Length == 0)
        {
            errors.Add(new FieldError(AddressLine1Field, ValidationRules.AddressLine1Required,
                "Enter the first line of the site address."));
        }
        else if (addressLine1.Length > SchemeLimits.AddressLineMaxLength)
        {
            errors.Add(AddressLineTooLong(AddressLine1Field));
        }

        String? addressLine2 = EmptyToNull(input.AddressLine2);
        if (addressLine2 is { Length: > SchemeLimits.AddressLineMaxLength })
        {
            errors.Add(AddressLineTooLong(AddressLine2Field));
        }

        String? town = EmptyToNull(input.Town);
        if (town is { Length: > SchemeLimits.TownMaxLength })
        {
            errors.Add(new FieldError(TownField, ValidationRules.TownTooLong,
                $"Town must be {SchemeLimits.TownMaxLength} characters or fewer."));
        }

        // ---- Postcode: V-07, V-08 ----
        String? postcode = null;
        if (String.IsNullOrWhiteSpace(input.Postcode))
        {
            errors.Add(new FieldError(PostcodeField, ValidationRules.PostcodeRequired, "Enter a postcode."));
        }
        else
        {
            postcode = Postcode.Normalise(input.Postcode);
            if (postcode is null)
            {
                errors.Add(new FieldError(PostcodeField, ValidationRules.PostcodeInvalid,
                    "Enter a valid UK postcode, for example SW1A 1AA."));
            }
        }

        // ---- Tenure mix: V-09, V-10, V-11 ----
        Dictionary<Tenure, TenureLine> lines = [];
        foreach (Tenure tenure in TenureExtensions.All)
        {
            TenureInput line = input.Tenures.GetValueOrDefault(tenure) ?? new TenureInput(null, null);
            lines[tenure] = ValidateTenure(tenure, line, errors);
        }

        if (errors.Count > errorsBefore)
        {
            return null;
        }

        return new ValidSchemeDetails(
            name,
            addressLine1,
            addressLine2,
            town,
            postcode!,
            new TenureMix(
                lines[Tenure.SocialRent],
                lines[Tenure.AffordableRent],
                lines[Tenure.SharedOwnership],
                lines[Tenure.MarketSale]));
    }

    private static TenureLine ValidateTenure(Tenure tenure, TenureInput line, List<FieldError> errors)
    {
        // A missing number of homes means 0 (FSD §3.5).
        Decimal homesValue = line.Homes ?? 0m;
        Boolean homesValid = homesValue == Decimal.Truncate(homesValue)
                             && homesValue is >= SchemeLimits.MinHomes and <= SchemeLimits.MaxHomes;

        if (!homesValid)
        {
            errors.Add(new FieldError(HomesField(tenure), ValidationRules.HomesOutOfRange,
                $"Number of homes must be a whole number between {SchemeLimits.MinHomes} and {SchemeLimits.MaxHomes:N0}."));
            return TenureLine.None;
        }

        Int32 homes = (Int32)homesValue;

        // With no homes, the average value is stored as 0 and ignored (FSD §3.5).
        if (homes == 0)
        {
            return TenureLine.None;
        }

        Decimal? averageValue = line.AverageValue;

        if (averageValue is null || averageValue == 0m)
        {
            errors.Add(new FieldError(AverageValueField(tenure), ValidationRules.AverageValueRequired,
                $"Enter an average value for {tenure.Label()}."));
            return TenureLine.None;
        }

        Boolean averageValid =
            averageValue.Value is >= SchemeLimits.MinAverageValue and <= SchemeLimits.MaxAverageValue
            && Math.Round(averageValue.Value, SchemeLimits.MoneyDecimalPlaces) == averageValue.Value;

        if (!averageValid)
        {
            errors.Add(new FieldError(AverageValueField(tenure), ValidationRules.AverageValueOutOfRange,
                "Average value must be between £0 and £10,000,000."));
            return TenureLine.None;
        }

        return new TenureLine(homes, averageValue.Value);
    }

    private static FieldError AddressLineTooLong(String field) =>
        new(field, ValidationRules.AddressLineTooLong,
            $"Address lines must be {SchemeLimits.AddressLineMaxLength} characters or fewer.");

    private static String? EmptyToNull(String? value)
    {
        String? trimmed = value?.Trim();
        return String.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
