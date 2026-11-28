using Common.Enums;
using housing_scheme_tracker_bal.Schemes;

namespace housing_scheme_tracker_bal.Validation;

/// <summary>
/// One tenure line exactly as received, before validation. Homes is a decimal so that a value such
/// as 2.5 can be reported as "not a whole number" rather than failing to read.
/// </summary>
public sealed record TenureInput(Decimal? Homes, Decimal? AverageValue);

/// <summary>
/// A scheme's name, site address and tenure mix exactly as received from a create or edit request.
/// A missing tenure counts as 0 homes (FSD §3.5).
/// </summary>
public sealed record SchemeInput(
    String? Name,
    String? AddressLine1,
    String? AddressLine2,
    String? Town,
    String? Postcode,
    IReadOnlyDictionary<Tenure, TenureInput> Tenures);

/// <summary>
/// Scheme details after validation and normalisation: text trimmed, empty optional fields as
/// <c>null</c>, postcode in standard form, and average value 0 where a tenure has no homes.
/// </summary>
public sealed record ValidSchemeDetails(
    String Name,
    String AddressLine1,
    String? AddressLine2,
    String? Town,
    String Postcode,
    TenureMix Tenures);
