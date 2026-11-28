using Common.Enums;
using MongoDB.Bson.Serialization.Attributes;

namespace housing_scheme_tracker_dal.Documents;

/// <summary>A housing scheme (FSD §3.4, TSD §4.2). The four tenure lines are embedded.</summary>
public sealed class SchemeDocument
{
    [BsonId]
    public Guid Id { get; set; }

    public Guid OrganisationId { get; set; }

    public String Name { get; set; } = String.Empty;

    public String AddressLine1 { get; set; } = String.Empty;

    public String? AddressLine2 { get; set; }

    public String? Town { get; set; }

    public String Postcode { get; set; } = String.Empty;

    public SchemeStatus Status { get; set; }

    public SchemeStatus? OnHoldFromStatus { get; set; }

    public SchemeTenuresDocument Tenures { get; set; } = new();

    /// <summary>Stored copies of calculated figures, rewritten on every save, so MongoDB can sort and
    /// total quickly (TSD §4.2, T-2). The bal calculation is the source of truth.</summary>
    public SchemeMetricsDocument Metrics { get; set; } = new();

    /// <summary>Lower-case name, address and postcode (with and without spaces), for search (TSD §4.2).</summary>
    public String SearchText { get; set; } = String.Empty;

    /// <summary>Starts at 1 and goes up on every change; detects conflicting edits (FSD §4.5).</summary>
    public Int32 Version { get; set; }

    public DateTime CreatedAt { get; set; }

    public PersonRefDocument CreatedBy { get; set; } = new();

    public DateTime UpdatedAt { get; set; }

    public PersonRefDocument UpdatedBy { get; set; } = new();
}

public sealed class SchemeTenuresDocument
{
    public TenureLineDocument SocialRent { get; set; } = new();

    public TenureLineDocument AffordableRent { get; set; } = new();

    public TenureLineDocument SharedOwnership { get; set; } = new();

    public TenureLineDocument MarketSale { get; set; } = new();
}

public sealed class TenureLineDocument
{
    public Int32 Homes { get; set; }

    public Decimal AverageValue { get; set; }
}

public sealed class SchemeMetricsDocument
{
    public Int32 TotalHomes { get; set; }

    public Decimal TotalGdv { get; set; }

    public Int32 AffordableHomes { get; set; }

    public Decimal AffordableGdv { get; set; }

    public Decimal? AffordablePercentHomes { get; set; }

    public TenureGdvDocument Gdv { get; set; } = new();
}

public sealed class TenureGdvDocument
{
    public Decimal SocialRent { get; set; }

    public Decimal AffordableRent { get; set; }

    public Decimal SharedOwnership { get; set; }

    public Decimal MarketSale { get; set; }
}

public sealed class PersonRefDocument
{
    public Guid Id { get; set; }

    public String Name { get; set; } = String.Empty;
}
