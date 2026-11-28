using System.Security.Claims;
using Common.Enums;
using Common.Exceptions;
using housing_scheme_tracker_bal.Abstractions;
using housing_scheme_tracker_backend.Security;

namespace housing_scheme_tracker_backend.RequestContext;

/// <summary>
/// Provides <see cref="ICurrentUser"/> to the bal from the session, which was checked against the
/// database at the start of the request (TSD §5.2). Throws <c>UNAUTHENTICATED</c> if there is no session.
/// </summary>
public sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal Principal =>
        httpContextAccessor.HttpContext?.User is { Identity.IsAuthenticated: true } user
            ? user
            : throw new UnauthenticatedException();

    public Guid UserId => Principal.UserId() ?? throw new UnauthenticatedException();

    public Guid OrganisationId => Principal.OrganisationIdOf() ?? throw new UnauthenticatedException();

    public String Name => Principal.FindFirstValue(ClaimTypes.Name) ?? String.Empty;

    public Role Role => Principal.RoleOf() ?? throw new UnauthenticatedException();
}
