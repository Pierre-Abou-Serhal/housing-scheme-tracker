using Common.Constants;
using Common.Settings;
using housing_scheme_tracker_backend.Middleware;
using housing_scheme_tracker_bal.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace housing_scheme_tracker_backend.Security;

/// <summary>
/// Cookie sessions (TSD §5.1, §5.2) and CSRF protection (TSD §5.4).
/// </summary>
public static class SessionCookie
{
    public const String CsrfHeaderName = "X-CSRF-Token";

    /// <summary>
    /// Over HTTPS the cookies use the <c>__Host-</c> prefix and are always <c>Secure</c>. Local development
    /// runs over plain HTTP through the Vite dev server, where browsers refuse <c>__Host-</c> cookies,
    /// so it uses unprefixed names instead.
    /// </summary>
    public static IServiceCollection AddSessionCookies(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        AuthSettings auth = configuration.GetSection(AuthSettings.SectionName).Get<AuthSettings>() ?? new AuthSettings();
        Boolean plainHttp = environment.IsDevelopment();
        String prefix = plainHttp ? String.Empty : "__Host-";
        CookieSecurePolicy secure = plainHttp ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

        services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = $"{prefix}hst-session";
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = secure;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.Path = "/";
                options.ExpireTimeSpan = TimeSpan.FromMinutes(auth.SessionMinutes);
                options.SlidingExpiration = true;

                options.Events = new CookieAuthenticationEvents
                {
                    OnValidatePrincipal = ValidateSessionAsync,

                    // An API never redirects to a login page: it answers with the FSD error body.
                    OnRedirectToLogin = context => ErrorResponses.WriteAsync(
                        context.HttpContext, ErrorCodes.Unauthenticated, "Your session has ended. Sign in again to continue."),
                    OnRedirectToAccessDenied = context => ErrorResponses.WriteAsync(
                        context.HttpContext, ErrorCodes.Forbidden, "You do not have permission to do this."),
                };
            })
            .AddScheme<AuthenticationSchemeOptions, OperatorKeyAuthentication>(OperatorKeyAuthentication.SchemeName, null);

        services.AddAntiforgery(options =>
        {
            options.HeaderName = CsrfHeaderName;
            options.Cookie.Name = $"{prefix}hst-csrf";
            options.Cookie.SecurePolicy = secure;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.Path = "/";
        });

        return services;
    }

    /// <summary>
    /// Runs on every request with a session cookie (TSD §5.2). Ends the session if the user is gone,
    /// was removed, or their security stamp changed (password changed or reset); refreshes the cookie if
    /// their role, name or password state changed, so changes apply from the next request.
    /// </summary>
    private static async Task ValidateSessionAsync(CookieValidatePrincipalContext context)
    {
        if (context.Principal?.UserId() is not { } userId)
        {
            await RejectAsync(context);
            return;
        }

        AuthService auth = context.HttpContext.RequestServices.GetRequiredService<AuthService>();
        SessionState? user = await auth.GetSessionStateAsync(userId, context.HttpContext.RequestAborted);

        if (user is null
            || !String.Equals(context.Principal.SecurityStampOf(), user.SecurityStamp, StringComparison.Ordinal)
            || context.Principal.OrganisationIdOf() != user.OrganisationId)
        {
            await RejectAsync(context);
            return;
        }

        if (context.Principal.IsOutOf(user))
        {
            context.ReplacePrincipal(SessionClaims.Build(user));
            context.ShouldRenew = true;
        }
    }

    private static async Task RejectAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
