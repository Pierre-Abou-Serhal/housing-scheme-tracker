using Common.Contracts.Audit;
using Common.Contracts.Errors;
using housing_scheme_tracker_bal.Services;
using housing_scheme_tracker_backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace housing_scheme_tracker_backend.Controllers;

/// <summary>The Audit screen for Admins (FSD §10.8): deleted schemes and user activity.</summary>
[Route($"{RoutePrefix}/audit")]
[Authorize(Policy = Policies.RequireAdmin)]
public sealed class AuditController(AuditService auditService) : BaseApiController
{
    /// <summary>Deleted schemes, newest deletion first.</summary>
    /// <param name="page">Page number, from 1.</param>
    /// <param name="pageSize">1 to 100; default 25.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    [HttpGet("deleted-schemes")]
    [ProducesResponseType<DeletedSchemePageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    public Task<DeletedSchemePageResponse> DeletedSchemes(
        [FromQuery] Int32 page = 1,
        [FromQuery] Int32 pageSize = AuditService.DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        auditService.DeletedSchemesAsync(page, pageSize, cancellationToken);

    /// <summary>A deleted scheme's last recorded details and its full history, newest first.</summary>
    [HttpGet("deleted-schemes/{schemeId:guid}")]
    [ProducesResponseType<DeletedSchemeDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public Task<DeletedSchemeDetailResponse> DeletedScheme(Guid schemeId, CancellationToken cancellationToken) =>
        auditService.DeletedSchemeAsync(schemeId, cancellationToken);

    /// <summary>Every user event (added, role changed, removed, restored, password reset), newest first.</summary>
    /// <param name="page">Page number, from 1.</param>
    /// <param name="pageSize">1 to 100; default 25.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    [HttpGet("users")]
    [ProducesResponseType<AuditEventPageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    public Task<AuditEventPageResponse> UserActivity(
        [FromQuery] Int32 page = 1,
        [FromQuery] Int32 pageSize = AuditService.DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        auditService.UserActivityAsync(page, pageSize, cancellationToken);
}
