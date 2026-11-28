using System.Security.Claims;
using Common.Enums;
using housing_scheme_tracker_bal.Services;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace housing_scheme_tracker_backend.Security;

/// <summary>
/// What the session cookie holds (TSD §5.2): user, organisation, role, security stamp, and whether a
/// temporary password must be replaced. Everything except the user ID is re-checked on every request.
/// </summary>
public static class SessionClaims
{
    public const String OrganisationId = "hst:org";
    public const String SecurityStamp = "hst:stamp";
    public const String MustChangePassword = "hst:mcp";

    public static ClaimsPrincipal Build(SignedInUser user) =>
        Build(user.UserId, user.OrganisationId, user.Name, user.Email, user.Role, user.MustChangePassword, user.SecurityStamp);

    public static ClaimsPrincipal Build(SessionState user) =>
        Build(user.UserId, user.OrganisationId, user.Name, user.Email, user.Role, user.MustChangePassword, user.SecurityStamp);

    public static ClaimsPrincipal Build(
        Guid userId, Guid organisationId, String name, String email, Role role, Boolean mustChangePassword, String securityStamp)
    {
        ClaimsIdentity identity = new(
        [
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(OrganisationId, organisationId.ToString()),
            new Claim(ClaimTypes.Name, name),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Role, role.ToString()),
            new Claim(MustChangePassword, mustChangePassword ? "true" : "false"),
            new Claim(SecurityStamp, securityStamp),
        ], CookieAuthenticationDefaults.AuthenticationScheme);

        return new ClaimsPrincipal(identity);
    }

    public static Guid? UserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out Guid id) ? id : null;

    public static Guid? OrganisationIdOf(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(OrganisationId), out Guid id) ? id : null;

    public static Role? RoleOf(this ClaimsPrincipal principal) =>
        Enum.TryParse(principal.FindFirstValue(ClaimTypes.Role), out Role role) ? role : null;

    public static Boolean MustChangePasswordOf(this ClaimsPrincipal principal) =>
        String.Equals(principal.FindFirstValue(MustChangePassword), "true", StringComparison.Ordinal);

    public static String? SecurityStampOf(this ClaimsPrincipal principal) =>
        principal.FindFirstValue(SecurityStamp);

    /// <summary>Whether the cookie's role, name or password state differ from the user's current state.</summary>
    public static Boolean IsOutOf(this ClaimsPrincipal principal, SessionState user) =>
        principal.RoleOf() != user.Role
        || principal.MustChangePasswordOf() != user.MustChangePassword
        || !String.Equals(principal.FindFirstValue(ClaimTypes.Name), user.Name, StringComparison.Ordinal)
        || !String.Equals(principal.FindFirstValue(ClaimTypes.Email), user.Email, StringComparison.Ordinal)
        || !String.Equals(principal.FindFirstValue(OrganisationId), user.OrganisationId.ToString(), StringComparison.Ordinal)
        || !String.Equals(principal.SecurityStampOf(), user.SecurityStamp, StringComparison.Ordinal)
        || !String.Equals(principal.UserId()?.ToString(), user.UserId.ToString(), StringComparison.Ordinal);
}
