using Common.Enums;

namespace Common.Contracts.Operator;

/// <summary>Body of <c>POST /operator/organisations</c> (FSD §10.9).</summary>
public sealed record CreateOrganisationRequest(String? OrganisationName, String? AdminName, String? AdminEmail);

/// <summary>Response of <c>POST /operator/organisations</c> (FSD §10.9).</summary>
public sealed record CreateOrganisationResponse(
    OrganisationSummary Organisation,
    AdminSummary Admin,
    String TemporaryPassword,
    DateTimeOffset TemporaryPasswordExpiresAt);

public sealed record OrganisationSummary(Guid Id, String Name, String Slug);

public sealed record AdminSummary(Guid Id, String Name, String Email, Role Role);
