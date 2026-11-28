using Common.Enums;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace housing_scheme_tracker_backend.Security;

/// <summary>
/// Authorisation policies matching the permissions table (FSD §9, TSD §5.3). Every controller action
/// names one of these, or <c>[AllowAnonymous]</c>; a test checks this.
/// </summary>
public static class Policies
{
    public const String RequireSignedIn = nameof(RequireSignedIn);
    public const String RequireEditor = nameof(RequireEditor);
    public const String RequireAdmin = nameof(RequireAdmin);
    public const String RequireOperator = nameof(RequireOperator);

    public static void Configure(AuthorizationOptions options)
    {
        AuthorizationPolicy signedIn = new AuthorizationPolicyBuilder(CookieAuthenticationDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .Build();

        options.AddPolicy(RequireSignedIn, signedIn);

        options.AddPolicy(RequireEditor, policy => policy
            .AddAuthenticationSchemes(CookieAuthenticationDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireRole(nameof(Role.Admin), nameof(Role.Editor)));

        options.AddPolicy(RequireAdmin, policy => policy
            .AddAuthenticationSchemes(CookieAuthenticationDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .RequireRole(nameof(Role.Admin)));

        options.AddPolicy(RequireOperator, policy => policy
            .AddAuthenticationSchemes(OperatorKeyAuthentication.SchemeName)
            .RequireAuthenticatedUser());

        // Anything without an explicit policy still requires a signed-in user.
        options.FallbackPolicy = signedIn;
    }
}

/// <summary>
/// Marks the few endpoints a user may call while they must still replace a temporary password
/// (FSD §4.6, §10.3): <c>/auth/me</c>, <c>/auth/change-password</c> and <c>/auth/sign-out</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class AllowWhilePasswordChangeRequiredAttribute : Attribute;
