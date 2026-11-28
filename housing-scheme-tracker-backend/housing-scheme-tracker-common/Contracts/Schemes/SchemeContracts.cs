using System.Text.Json.Serialization;
using Common.Enums;
using Common.Serialization;

namespace Common.Contracts.Schemes;

// Scheme API shapes (FSD §10.5). Money is sent as strings with 2 decimal places and percentages with 4,
// so no precision is lost (FSD §10.1). Values that cannot be worked out are null.

/// <summary>One tenure line as sent by the client. Average value may be a number or a string.</summary>
public sealed record TenureRequest(
    Decimal? Homes,
    [property: JsonConverter(typeof(MoneyJsonConverter))] Decimal? AverageValue);

/// <summary>The four tenure lines, keyed as in the FSD (<c>socialRent</c>, …).</summary>
public sealed record TenuresRequest(
    TenureRequest? SocialRent,
    TenureRequest? AffordableRent,
    TenureRequest? SharedOwnership,
    TenureRequest? MarketSale);

/// <summary>Body of <c>POST /schemes</c> (FSD §10.5). The status is never sent: new schemes start at Appraisal.</summary>
public sealed record CreateSchemeRequest(
    String? Name,
    String? AddressLine1,
    String? AddressLine2,
    String? Town,
    String? Postcode,
    TenuresRequest? Tenures);

public sealed record TenureFiguresResponse(
    Int32 Homes,
    [property: JsonConverter(typeof(MoneyJsonConverter))] Decimal AverageValue,
    [property: JsonConverter(typeof(MoneyJsonConverter))] Decimal Gdv,
    [property: JsonConverter(typeof(PercentJsonConverter))] Decimal? ShareOfHomes,
    [property: JsonConverter(typeof(PercentJsonConverter))] Decimal? ShareOfGdv);

public sealed record TenuresResponse(
    TenureFiguresResponse SocialRent,
    TenureFiguresResponse AffordableRent,
    TenureFiguresResponse SharedOwnership,
    TenureFiguresResponse MarketSale);

public sealed record MetricsResponse(
    Int32 TotalHomes,
    [property: JsonConverter(typeof(MoneyJsonConverter))] Decimal TotalGdv,
    Int32 AffordableHomes,
    [property: JsonConverter(typeof(MoneyJsonConverter))] Decimal AffordableGdv,
    [property: JsonConverter(typeof(PercentJsonConverter))] Decimal? AffordablePercentHomes,
    [property: JsonConverter(typeof(PercentJsonConverter))] Decimal? AffordablePercentValue,
    [property: JsonConverter(typeof(MoneyJsonConverter))] Decimal? BlendedAverageValue);

public sealed record PersonRef(Guid Id, String Name);

/// <summary>The scheme object (FSD §10.5).</summary>
public sealed record SchemeResponse(
    Guid Id,
    String Name,
    String AddressLine1,
    String? AddressLine2,
    String? Town,
    String Postcode,
    SchemeStatus Status,
    SchemeStatus? OnHoldFromStatus,
    TenuresResponse Tenures,
    MetricsResponse Metrics,
    IReadOnlyList<SchemeStatus> AllowedTransitions,
    Int32 Version,
    DateTimeOffset CreatedAt,
    PersonRef CreatedBy,
    DateTimeOffset UpdatedAt,
    PersonRef UpdatedBy);

/// <summary>One row of the pipeline list (FSD §5.4, §10.5).</summary>
public sealed record SchemeSummaryResponse(
    Guid Id,
    String Name,
    String? Town,
    String Postcode,
    SchemeStatus Status,
    SchemeStatus? OnHoldFromStatus,
    MetricsResponse Metrics,
    DateTimeOffset UpdatedAt);

public sealed record TenureTotalResponse(
    Int32 Homes,
    [property: JsonConverter(typeof(MoneyJsonConverter))] Decimal Gdv);

public sealed record TenureTotalsResponse(
    TenureTotalResponse SocialRent,
    TenureTotalResponse AffordableRent,
    TenureTotalResponse SharedOwnership,
    TenureTotalResponse MarketSale);

/// <summary>Totals for a set of schemes: percentages are worked out from the sums (FSD §4.2).</summary>
public sealed record TotalsResponse(
    Int32 TotalHomes,
    [property: JsonConverter(typeof(MoneyJsonConverter))] Decimal TotalGdv,
    Int32 AffordableHomes,
    [property: JsonConverter(typeof(PercentJsonConverter))] Decimal? AffordablePercentHomes,
    [property: JsonConverter(typeof(PercentJsonConverter))] Decimal? AffordablePercentValue,
    TenureTotalsResponse ByTenure);

public sealed record StatusTotalsResponse(
    SchemeStatus Status,
    Int32 SchemeCount,
    Int32 TotalHomes,
    [property: JsonConverter(typeof(MoneyJsonConverter))] Decimal TotalGdv,
    TenureTotalsResponse ByTenure);

/// <summary>The totals panel (FSD §5.4, BRD FR-4.6, FR-5.9, FR-5.10): every matching scheme, not just one page.</summary>
public sealed record PipelineSummaryResponse(
    Int32 SchemeCount,
    TotalsResponse Totals,
    IReadOnlyList<StatusTotalsResponse> ByStatus);

/// <summary>Response of <c>GET /schemes</c> (FSD §10.5).</summary>
public sealed record SchemeListResponse(
    IReadOnlyList<SchemeSummaryResponse> Items,
    Int32 Page,
    Int32 PageSize,
    Int64 TotalItems,
    Int32 TotalPages,
    PipelineSummaryResponse Summary);

/// <summary>Body of <c>PUT /schemes/{id}</c>: the create body plus the version that was loaded (FSD §10.5).</summary>
public sealed record UpdateSchemeRequest(
    String? Name,
    String? AddressLine1,
    String? AddressLine2,
    String? Town,
    String? Postcode,
    TenuresRequest? Tenures,
    Int32? Version);

/// <summary>Body of <c>POST /schemes/{id}/status</c> (FSD §10.5). To resume, send the status it was on hold from.</summary>
public sealed record ChangeStatusRequest(String? ToStatus, String? Comment, Int32? Version);

/// <summary>Headline figures for active schemes (FSD §5.3, BRD FR-6.1).</summary>
public sealed record DashboardHeadlineResponse(
    Int32 ActiveSchemes,
    Int32 TotalHomes,
    [property: JsonConverter(typeof(MoneyJsonConverter))] Decimal TotalGdv,
    Int32 AffordableHomes,
    [property: JsonConverter(typeof(PercentJsonConverter))] Decimal? AffordablePercentHomes,
    [property: JsonConverter(typeof(PercentJsonConverter))] Decimal? AffordablePercentValue);

public sealed record TenureShareResponse(
    Int32 Homes,
    [property: JsonConverter(typeof(PercentJsonConverter))] Decimal? ShareOfHomes);

public sealed record TenureMixResponse(
    TenureShareResponse SocialRent,
    TenureShareResponse AffordableRent,
    TenureShareResponse SharedOwnership,
    TenureShareResponse MarketSale);

/// <summary>
/// Response of <c>GET /dashboard</c> (FSD §10.6). <see cref="Headline"/> and <see cref="TenureMix"/> cover
/// active schemes; <see cref="ByStatus"/> covers every status except Dropped, in lifecycle order.
/// </summary>
public sealed record DashboardResponse(
    DashboardHeadlineResponse Headline,
    IReadOnlyList<StatusTotalsResponse> ByStatus,
    TenureMixResponse TenureMix);
