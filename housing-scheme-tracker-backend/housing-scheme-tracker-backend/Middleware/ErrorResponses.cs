using System.Text.Json;
using Common.Constants;
using Common.Contracts.Errors;

namespace housing_scheme_tracker_backend.Middleware;

/// <summary>
/// Writes the FSD error body (FSD §10.2) and maps each error code to its HTTP status, in one place.
/// </summary>
public static class ErrorResponses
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
        [ErrorCodes.TooManyRequests] = StatusCodes.Status429TooManyRequests,
        [ErrorCodes.InternalError] = StatusCodes.Status500InternalServerError,
    };

    public static Int32 StatusFor(String code) =>
        StatusByCode.GetValueOrDefault(code, StatusCodes.Status400BadRequest);

    public static ErrorResponse Body(HttpContext context, String code, String message, IReadOnlyList<FieldError>? fields = null) =>
        new(new ErrorBody(code, message, context.TraceIdentifier, fields));

    public static Task WriteAsync(
        HttpContext context,
        String code,
        String message,
        IReadOnlyList<FieldError>? fields = null)
    {
        context.Response.StatusCode = StatusFor(code);
        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.Headers.CacheControl = "no-store";

        return context.Response.WriteAsJsonAsync(Body(context, code, message, fields), JsonOptions);
    }
}
