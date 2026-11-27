using System.Text.Json;
using Common.Constants;
using Common.Contracts.Errors;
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
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly Dictionary<String, Int32> StatusByCode = new()
    {
        [ErrorCodes.ValidationFailed] = StatusCodes.Status400BadRequest,
        [ErrorCodes.BadRequest] = StatusCodes.Status400BadRequest,
        [ErrorCodes.Unauthenticated] = StatusCodes.Status401Unauthorized,
        [ErrorCodes.InvalidCredentials] = StatusCodes.Status401Unauthorized,
        [ErrorCodes.TemporaryPasswordExpired] = StatusCodes.Status401Unauthorized,
        [ErrorCodes.Forbidden] = StatusCodes.Status403Forbidden,
        [ErrorCodes.PasswordChangeRequired] = StatusCodes.Status403Forbidden,
        [ErrorCodes.CsrfFailed] = StatusCodes.Status403Forbidden,
        [ErrorCodes.NotFound] = StatusCodes.Status404NotFound,
        [ErrorCodes.DuplicateName] = StatusCodes.Status409Conflict,
        [ErrorCodes.DuplicateEmail] = StatusCodes.Status409Conflict,
        [ErrorCodes.VersionConflict] = StatusCodes.Status409Conflict,
        [ErrorCodes.InvalidTransition] = StatusCodes.Status422UnprocessableEntity,
        [ErrorCodes.NoHomes] = StatusCodes.Status422UnprocessableEntity,
        [ErrorCodes.LastAdmin] = StatusCodes.Status422UnprocessableEntity,
        [ErrorCodes.NotRemoved] = StatusCodes.Status422UnprocessableEntity,
        [ErrorCodes.AccountLocked] = StatusCodes.Status423Locked,
    };

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (AppException exception) when (!context.Response.HasStarted)
        {
            Int32 status = StatusByCode.GetValueOrDefault(exception.Code, StatusCodes.Status400BadRequest);
            await WriteErrorAsync(context, status, exception.Code, exception.Message, exception.Fields);
        }
        catch (Exception exception) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
        {
            logger.LogError(exception, "Unhandled exception while processing {Method} {Path}",
                context.Request.Method, context.Request.Path);

            await WriteErrorAsync(context, StatusCodes.Status500InternalServerError,
                ErrorCodes.InternalError, "Something went wrong. Please try again.", fields: null);
        }
    }

    private static Task WriteErrorAsync(
        HttpContext context,
        Int32 status,
        String code,
        String message,
        IReadOnlyList<FieldError>? fields)
    {
        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";

        ErrorResponse body = new(new ErrorBody(code, message, context.TraceIdentifier, fields));

        return context.Response.WriteAsJsonAsync(body, JsonOptions);
    }
}
