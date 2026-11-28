using Common.Contracts.Errors;
using housing_scheme_tracker_bal.Schemes;
using housing_scheme_tracker_bal.Services;
using housing_scheme_tracker_backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace housing_scheme_tracker_backend.Controllers;

/// <summary>The pipeline CSV export (FSD §10.6). The route stays under <c>/schemes</c> (TSD §3.2).</summary>
[Route($"{RoutePrefix}/schemes/export")]
public sealed class ExportController(ExportService exportService) : BaseApiController
{
    /// <summary>
    /// Downloads every scheme matching the search and filter, in the chosen order, as CSV (FSD §7). Takes the
    /// same <c>q</c>, <c>status</c>, <c>sort</c> and <c>order</c> as <c>GET /schemes</c>, and ignores paging.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = Policies.RequireSignedIn)]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest, "application/json")]
    public async Task<EmptyResult> Export(
        [FromQuery] String? q,
        [FromQuery] String[]? status,
        [FromQuery] String? sort,
        [FromQuery] String? order,
        CancellationToken cancellationToken)
    {
        // Checked before anything is written, so a bad request still gets a proper error response.
        PipelineView view = PipelineView.Parse(status, q, sort, order);
        String fileName = await exportService.FileNameAsync(cancellationToken);

        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers[HeaderNames.ContentDisposition] =
            new ContentDispositionHeaderValue("attachment") { FileName = fileName }.ToString();
        Response.Headers[HeaderNames.CacheControl] = "no-store";

        await exportService.WriteAsync(view, Response.Body, cancellationToken);
        return new EmptyResult();
    }
}
