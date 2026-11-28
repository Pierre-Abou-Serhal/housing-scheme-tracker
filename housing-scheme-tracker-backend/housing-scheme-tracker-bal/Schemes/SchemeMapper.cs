using System.Globalization;
using Common.Contracts.Schemes;
using Common.Enums;
using housing_scheme_tracker_bal.Validation;
using housing_scheme_tracker_dal.Documents;

namespace housing_scheme_tracker_bal.Schemes;

/// <summary>Converts between scheme documents, calculations and API shapes.</summary>
public static class SchemeMapper
{
    public static TenureMix ToMix(SchemeTenuresDocument tenures) => new(
        Line(tenures.SocialRent),
        Line(tenures.AffordableRent),
        Line(tenures.SharedOwnership),
        Line(tenures.MarketSale));

    public static SchemeTenuresDocument ToDocument(TenureMix mix) => new()
    {
        SocialRent = Line(mix.SocialRent),
        AffordableRent = Line(mix.AffordableRent),
        SharedOwnership = Line(mix.SharedOwnership),
        MarketSale = Line(mix.MarketSale),
    };

    /// <summary>The stored copy of the figures (TSD §4.2).</summary>
    public static SchemeMetricsDocument ToDocument(SchemeMetrics metrics) => new()
    {
        TotalHomes = metrics.TotalHomes,
        TotalGdv = metrics.TotalGdv,
        AffordableHomes = metrics.AffordableHomes,
        AffordableGdv = metrics.AffordableGdv,
        AffordablePercentHomes = metrics.AffordablePercentHomes,
        Gdv = new TenureGdvDocument
        {
            SocialRent = metrics.Tenures[Tenure.SocialRent].Gdv,
            AffordableRent = metrics.Tenures[Tenure.AffordableRent].Gdv,
            SharedOwnership = metrics.Tenures[Tenure.SharedOwnership].Gdv,
            MarketSale = metrics.Tenures[Tenure.MarketSale].Gdv,
        },
    };

    /// <summary>Request tenure lines, exactly as received, for validation.</summary>
    public static IReadOnlyDictionary<Tenure, TenureInput> ToInput(TenuresRequest? tenures)
    {
        Dictionary<Tenure, TenureInput> input = [];
        Add(Tenure.SocialRent, tenures?.SocialRent);
        Add(Tenure.AffordableRent, tenures?.AffordableRent);
        Add(Tenure.SharedOwnership, tenures?.SharedOwnership);
        Add(Tenure.MarketSale, tenures?.MarketSale);
        return input;

        void Add(Tenure tenure, TenureRequest? line)
        {
            if (line is not null)
            {
                input[tenure] = new TenureInput(line.Homes, line.AverageValue);
            }
        }
    }

    /// <summary>
    /// Lower-case name, address lines, town and postcode, with the postcode both with and without its
    /// space, so a search for "ls14" or "ls1 4" both match (TSD §4.2).
    /// </summary>
    public static String SearchText(String name, String addressLine1, String? addressLine2, String? town, String postcode) =>
        String.Join('|', new[] { name, addressLine1, addressLine2, town, postcode.Replace(" ", "", StringComparison.Ordinal), postcode }
            .Where(part => !String.IsNullOrWhiteSpace(part))
            .Select(part => part!.Trim().ToLowerInvariant()));

    /// <summary>The scheme object (FSD §10.5). Figures are always recalculated from the tenure lines.</summary>
    public static SchemeResponse ToResponse(SchemeDocument scheme, IReadOnlyList<SchemeStatus> allowedTransitions)
    {
        TenureMix mix = ToMix(scheme.Tenures);
        SchemeMetrics metrics = SchemeMetricsCalculator.Calculate(mix);

        return new SchemeResponse(
            scheme.Id,
            scheme.Name,
            scheme.AddressLine1,
            scheme.AddressLine2,
            scheme.Town,
            scheme.Postcode,
            scheme.Status,
            scheme.OnHoldFromStatus,
            ToTenures(mix, metrics),
            ToResponse(metrics),
            allowedTransitions,
            scheme.Version,
            Utc(scheme.CreatedAt),
            new PersonRef(scheme.CreatedBy.Id, scheme.CreatedBy.Name),
            Utc(scheme.UpdatedAt),
            new PersonRef(scheme.UpdatedBy.Id, scheme.UpdatedBy.Name));
    }

    /// <summary>Each tenure's homes, average value, GDV and shares.</summary>
    public static TenuresResponse ToTenures(TenureMix mix, SchemeMetrics metrics)
    {
        return new TenuresResponse(
            Figures(Tenure.SocialRent),
            Figures(Tenure.AffordableRent),
            Figures(Tenure.SharedOwnership),
            Figures(Tenure.MarketSale));

        TenureFiguresResponse Figures(Tenure tenure)
        {
            TenureFigures figures = metrics.Tenures[tenure];
            return new TenureFiguresResponse(figures.Homes, mix[tenure].AverageValue, figures.Gdv, figures.ShareOfHomes, figures.ShareOfGdv);
        }
    }

    public static SchemeSummaryResponse ToSummary(SchemeDocument scheme) => new(
        scheme.Id,
        scheme.Name,
        scheme.Town,
        scheme.Postcode,
        scheme.Status,
        scheme.OnHoldFromStatus,
        ToResponse(SchemeMetricsCalculator.Calculate(ToMix(scheme.Tenures))),
        Utc(scheme.UpdatedAt));

    public static MetricsResponse ToResponse(SchemeMetrics metrics) => new(
        metrics.TotalHomes,
        metrics.TotalGdv,
        metrics.AffordableHomes,
        metrics.AffordableGdv,
        metrics.AffordablePercentHomes,
        metrics.AffordablePercentValue,
        metrics.BlendedAverageValue);

    public static TotalsResponse ToTotals(SchemeMetrics metrics) => new(
        metrics.TotalHomes,
        metrics.TotalGdv,
        metrics.AffordableHomes,
        metrics.AffordablePercentHomes,
        metrics.AffordablePercentValue,
        ToTenureTotals(metrics));

    public static TenureTotalsResponse ToTenureTotals(SchemeMetrics metrics)
    {
        return new TenureTotalsResponse(
            Total(Tenure.SocialRent),
            Total(Tenure.AffordableRent),
            Total(Tenure.SharedOwnership),
            Total(Tenure.MarketSale));

        TenureTotalResponse Total(Tenure tenure) => new(metrics.Tenures[tenure].Homes, metrics.Tenures[tenure].Gdv);
    }

    /// <summary>Text for an audit change: money with 2 decimal places, invariant culture.</summary>
    public static String AuditValue(Decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    public static String AuditValue(Int32 value) => value.ToString(CultureInfo.InvariantCulture);

    private static TenureLine Line(TenureLineDocument line) => new(line.Homes, line.AverageValue);

    private static TenureLineDocument Line(TenureLine line) => new() { Homes = line.Homes, AverageValue = line.AverageValue };

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
