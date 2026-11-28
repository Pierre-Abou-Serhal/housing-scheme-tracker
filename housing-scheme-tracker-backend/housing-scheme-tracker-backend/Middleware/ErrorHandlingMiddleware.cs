using Common.Constants;
using Common.Exceptions;

namespace housing_scheme_tracker_backend.Middleware;

/// <summary>
/// Turns exceptions into the FSD error body (FSD §10.2, TSD §6.3). Expected failures keep
/// their code; anything else becomes <c>INTERNAL_ERROR</c> with no internal details.
/// </summary>
public sealed class ErrorHandlingMiddleware(
    RequestDelegate next,
    ILogger<ErrorHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (AppException exception) when (!context.Response.HasStarted)
        {
            context.Response.Clear();
            await ErrorResponses.WriteAsync(context, exception.Code, exception.Message, exception.Fields);
        }
        catch (Exception exception) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
        {
            logger.LogError(exception, "Unhandled exception while processing {Method} {Path}",
                context.Request.Method, context.Request.Path);

            context.Response.Clear();
            await ErrorResponses.WriteAsync(context, ErrorCodes.InternalError, "Something went wrong. Please try again.");
        }
    }
}
