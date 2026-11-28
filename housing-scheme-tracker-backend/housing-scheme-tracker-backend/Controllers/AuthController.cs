using System.Security.Claims;
using Common.Contracts.Auth;
using Common.Contracts.Errors;
using housing_scheme_tracker_bal.Abstractions;
using housing_scheme_tracker_bal.Services;
using housing_scheme_tracker_backend.Security;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace housing_scheme_tracker_backend.Controllers;

/// <summary>Sign-in, sign-out, the current session and changing one's own password (FSD §10.4).</summary>
[Route($"{RoutePrefix}/auth")]
public sealed class AuthController(AuthService auth, IAntiforgery antiforgery, ICurrentUser currentUser) : BaseApiController
{
    public const String SignInRateLimit = "sign-in";

    /// <summary>Signs in with email and password and starts a session cookie.</summary>
    /// <remarks>Returns the user, their organisation and the CSRF token to send as <c>X-CSRF-Token</c>
    /// on every later POST, PUT, PATCH and DELETE.</remarks>
    [HttpPost("sign-in")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    [EnableRateLimiting(SignInRateLimit)]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status423Locked)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status429TooManyRequests)]
    public async Task<SessionResponse> SignIn(SignInRequest request, CancellationToken cancellationToken)
    {
        SignedInUser user = await auth.SignInAsync(request.Email, request.Password, cancellationToken);

        await StartSessionAsync(SessionClaims.Build(user));

        return new SessionResponse(
            new SessionUser(user.UserId, user.Name, user.Email, user.Role, user.MustChangePassword),
            new SessionOrganisation(user.OrganisationId, user.OrganisationName),
            CsrfToken());
    }

    /// <summary>Ends the session.</summary>
    [HttpPost("sign-out")]
    [Authorize(Policy = Policies.RequireSignedIn)]
    [AllowWhilePasswordChangeRequired]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> SignOutUser()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    /// <summary>The signed-in user, their organisation, and a CSRF token.</summary>
    [HttpGet("me")]
    [Authorize(Policy = Policies.RequireSignedIn)]
    [AllowWhilePasswordChangeRequired]
    [ProducesResponseType<SessionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    public async Task<SessionResponse> Me(CancellationToken cancellationToken)
    {
        (SessionState user, var organisation) = await auth.GetSessionAsync(currentUser.UserId, cancellationToken);

        return new SessionResponse(
            new SessionUser(user.UserId, user.Name, user.Email, user.Role, user.MustChangePassword),
            new SessionOrganisation(organisation.Id, organisation.Name),
            CsrfToken());
    }

    /// <summary>Changes the signed-in user's own password. Their other sessions end.</summary>
    /// <remarks><c>currentPassword</c> may be left out only while a temporary password must be replaced.</remarks>
    [HttpPost("change-password")]
    [Authorize(Policy = Policies.RequireSignedIn)]
    [AllowWhilePasswordChangeRequired]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<NoContentResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        String stamp = await auth.ChangePasswordAsync(
            currentUser.UserId, request.CurrentPassword, request.NewPassword, cancellationToken);

        // Re-issue this session's cookie with the new stamp, so only the user's other sessions end.
        SessionState user = await auth.GetSessionStateAsync(currentUser.UserId, cancellationToken)
                            ?? throw new InvalidOperationException("The user disappeared while changing their password.");
        await StartSessionAsync(SessionClaims.Build(user with { SecurityStamp = stamp }));

        return NoContent();
    }

    private async Task StartSessionAsync(ClaimsPrincipal principal)
    {
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = false });

        // The CSRF token is tied to the user, so it must be issued for the new session's identity.
        HttpContext.User = principal;
    }

    private String CsrfToken() =>
        antiforgery.GetAndStoreTokens(HttpContext).RequestToken
        ?? throw new InvalidOperationException("No CSRF token was generated.");
}
