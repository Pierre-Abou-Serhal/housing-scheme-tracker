using Common.Contracts.Audit;
using Common.Contracts.Errors;
using Common.Contracts.Schemes;
using Common.Enums;
using Common.Exceptions;
using housing_scheme_tracker_bal.Schemes;
using housing_scheme_tracker_bal.Services;
using housing_scheme_tracker_backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace housing_scheme_tracker_backend.Controllers;

/// <summary>Schemes (FSD §10.5).</summary>
[Route($"{RoutePrefix}/schemes")]
public sealed class SchemesController(SchemeService schemeService, AuditService auditService) : BaseApiController
{
    /// <summary>The pipeline: one page of schemes, with totals for every matching scheme.</summary>
    /// <param name="q">Search text: any part of the name, address lines, town or postcode, ignoring case.
    /// Postcodes match with or without the space.</param>
    /// <param name="status">Statuses to include, repeatable (<c>?status=PLANNING&amp;status=ON_SITE</c>).
    /// Defaults to the four active statuses.</param>
    /// <param name="sort"><c>name</c>, <c>status</c> (lifecycle order), <c>totalHomes</c>,
    /// <c>affordablePercentHomes</c>, <c>totalGdv</c> or <c>updatedAt</c> (default). Ties are broken by name.</param>
    /// <param name="order"><c>asc</c> or <c>desc</c> (default).</param>
    /// <param name="page">Page number, from 1.</param>
    /// <param name="pageSize">1 to 100; default 50.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    [HttpGet]
    [Authorize(Policy = Policies.RequireSignedIn)]
    [ProducesResponseType<SchemeListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    public Task<SchemeListResponse> List(
        [FromQuery] String? q,
        [FromQuery] String[]? status,
        [FromQuery] String? sort,
        [FromQuery] String? order,
        [FromQuery] Int32 page = 1,
        [FromQuery] Int32 pageSize = SchemeService.DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        schemeService.ListAsync(PipelineView.Parse(status, q, sort, order), page, pageSize, cancellationToken);

    /// <summary>Creates a scheme. It starts at Appraisal.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.RequireEditor)]
    [ProducesResponseType<SchemeResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SchemeResponse>> Create(CreateSchemeRequest request, CancellationToken cancellationToken)
    {
        SchemeResponse created = await schemeService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>Replaces a scheme's name, address and tenure mix. Send the version you loaded.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.RequireEditor)]
    [ProducesResponseType<SchemeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public Task<SchemeResponse> Update(Guid id, UpdateSchemeRequest request, CancellationToken cancellationToken) =>
        schemeService.UpdateAsync(id, request, cancellationToken);

    /// <summary>Changes a scheme's status. Only the moves listed in <c>allowedTransitions</c> are accepted.</summary>
    [HttpPost("{id:guid}/status")]
    [Authorize(Policy = Policies.RequireEditor)]
    [ProducesResponseType<SchemeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status422UnprocessableEntity)]
    public Task<SchemeResponse> ChangeStatus(Guid id, ChangeStatusRequest request, CancellationToken cancellationToken) =>
        schemeService.ChangeStatusAsync(id, request, cancellationToken);

    /// <summary>Deletes a scheme permanently. Admins only. Its history stays available to Admins.</summary>
    /// <param name="id">The scheme.</param>
    /// <param name="version">The version you loaded.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.RequireAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<NoContentResult> Delete(Guid id, [FromQuery] Int32? version, CancellationToken cancellationToken)
    {
        await schemeService.DeleteAsync(id, version, cancellationToken);
        return NoContent();
    }

    /// <summary>One scheme. A scheme of another organisation is reported as not found.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.RequireSignedIn)]
    [ProducesResponseType<SchemeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public Task<SchemeResponse> Get(Guid id, CancellationToken cancellationToken) =>
        schemeService.GetAsync(id, cancellationToken);

    /// <summary>A scheme's history, newest first. A deleted scheme's history is under Audit, for Admins.</summary>
    /// <param name="id">The scheme.</param>
    /// <param name="page">Page number, from 1.</param>
    /// <param name="pageSize">1 to 100; default 25.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    [HttpGet("{id:guid}/history")]
    [Authorize(Policy = Policies.RequireSignedIn)]
    [ProducesResponseType<AuditEventPageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public Task<AuditEventPageResponse> History(
        Guid id,
        [FromQuery] Int32 page = 1,
        [FromQuery] Int32 pageSize = AuditService.DefaultPageSize,
        CancellationToken cancellationToken = default) =>
        auditService.SchemeHistoryAsync(id, page, pageSize, cancellationToken);
}
