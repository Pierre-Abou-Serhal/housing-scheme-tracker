using housing_scheme_tracker_bal.Abstractions;
using housing_scheme_tracker_backend.Controllers;
using housing_scheme_tracker_backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace housing_scheme_tracker_backend_tests;

/// <summary>
/// Test-only endpoints, one per policy, used to check permissions, CSRF and the password-change rule
/// before the real feature endpoints exist. Added to the API only by <see cref="TestApiFactory"/>.
/// </summary>
[Route($"{RoutePrefix}/test")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class TestEndpointsController(ICurrentUser currentUser) : BaseApiController
{
    public sealed record WhoAmI(Guid UserId, Guid OrganisationId, String Role);

    [HttpGet("signed-in")]
    [Authorize(Policy = Policies.RequireSignedIn)]
    public WhoAmI SignedIn() => new(currentUser.UserId, currentUser.OrganisationId, currentUser.Role.ToString());

    [HttpGet("editor")]
    [Authorize(Policy = Policies.RequireEditor)]
    public WhoAmI Editor() => SignedIn();

    [HttpGet("admin")]
    [Authorize(Policy = Policies.RequireAdmin)]
    public WhoAmI Admin() => SignedIn();

    [HttpPost("change")]
    [Authorize(Policy = Policies.RequireSignedIn)]
    public WhoAmI Change() => SignedIn();

    /// <summary>No policy at all: the fallback policy must still require a session.</summary>
    [HttpGet("no-policy")]
    public WhoAmI NoPolicy() => SignedIn();
}
