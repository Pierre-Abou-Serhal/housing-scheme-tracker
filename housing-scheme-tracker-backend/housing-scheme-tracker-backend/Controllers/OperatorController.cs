using Common.Contracts.Errors;
using Common.Contracts.Operator;
using housing_scheme_tracker_bal.Services;
using housing_scheme_tracker_backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace housing_scheme_tracker_backend.Controllers;

/// <summary>Platform operator API (FSD §10.9). Authenticated with the operator key, not a session.</summary>
[Route($"{RoutePrefix}/operator")]
[Authorize(Policy = Policies.RequireOperator)]
[IgnoreAntiforgeryToken]
public sealed class OperatorController(OperatorService operatorService) : BaseApiController
{
    /// <summary>Creates an organisation and its first Admin, who gets a temporary password.</summary>
    /// <remarks>The temporary password is returned only in this response and expires after 72 hours.</remarks>
    [HttpPost("organisations")]
    [ProducesResponseType<CreateOrganisationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateOrganisationResponse>> CreateOrganisation(
        CreateOrganisationRequest request, CancellationToken cancellationToken)
    {
        CreateOrganisationResponse created = await operatorService.CreateOrganisationAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }
}
