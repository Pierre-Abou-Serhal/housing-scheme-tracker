using Common.Contracts.Errors;
using Common.Contracts.Schemes;
using Common.Enums;
using Common.Exceptions;
using housing_scheme_tracker_bal.Services;
using housing_scheme_tracker_backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace housing_scheme_tracker_backend.Controllers;

/// <summary>Schemes (FSD §10.5).</summary>
[Route($"{RoutePrefix}/schemes")]
public sealed class SchemesController(SchemeService schemeService) : BaseApiController
{
    /// <summary>The pipeline: one page of schemes, with totals for every matching scheme.</summary>
    /// <param name="status">Statuses to include, repeatable (<c>?status=PLANNING&amp;status=ON_SITE</c>).
    /// Defaults to the four active statuses.</param>
    /// <param name="page">Page number, from 1.</param>
    /// <param name="pageSize">1 to 100; default 50.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    [HttpGet]
    [Authorize(Policy = Policies.RequireSignedIn)]
    [ProducesResponseType<SchemeListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    public Task<SchemeListResponse> List(
        [FromQuery] String[]? status,
        [FromQuery] Int32 page = 1,
        [FromQuery] Int32 pageSize = SchemeService.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        List<SchemeStatus> statuses = [];
        foreach (String code in status ?? [])
        {
            if (!SchemeStatusExtensions.TryParseCode(code, out SchemeStatus parsed))
            {
                throw new BadRequestException($"'{code}' is not a scheme status.");
            }

            statuses.Add(parsed);
        }

        return schemeService.ListAsync(statuses, page, pageSize, cancellationToken);
    }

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

    /// <summary>One scheme. A scheme of another organisation is reported as not found.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.RequireSignedIn)]
    [ProducesResponseType<SchemeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public Task<SchemeResponse> Get(Guid id, CancellationToken cancellationToken) =>
        schemeService.GetAsync(id, cancellationToken);
}
