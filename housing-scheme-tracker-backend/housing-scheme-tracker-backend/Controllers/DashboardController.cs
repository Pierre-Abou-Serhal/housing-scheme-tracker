using Common.Contracts.Schemes;
using housing_scheme_tracker_bal.Services;
using housing_scheme_tracker_backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace housing_scheme_tracker_backend.Controllers;

/// <summary>Dashboard figures (FSD §10.6).</summary>
[Route($"{RoutePrefix}/dashboard")]
public sealed class DashboardController(DashboardService dashboard) : BaseApiController
{
    /// <summary>
    /// Headline figures and tenure mix for active schemes, and homes and GDV by status (all statuses
    /// except Dropped), split by tenure.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Policies.RequireSignedIn)]
    [ProducesResponseType<DashboardResponse>(StatusCodes.Status200OK)]
    public Task<DashboardResponse> Get(CancellationToken cancellationToken) => dashboard.GetAsync(cancellationToken);
}
