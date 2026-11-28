namespace Common.Constants;

/// <summary>
/// Error codes returned in <c>error.code</c> (FSD §10.2).
/// </summary>
public static class ErrorCodes
{
    public const String ValidationFailed = "VALIDATION_FAILED";
    public const String BadRequest = "BAD_REQUEST";
    public const String Unauthenticated = "UNAUTHENTICATED";
    public const String InvalidCredentials = "INVALID_CREDENTIALS";
    public const String TemporaryPasswordExpired = "TEMPORARY_PASSWORD_EXPIRED";
    public const String Forbidden = "FORBIDDEN";
    public const String PasswordChangeRequired = "PASSWORD_CHANGE_REQUIRED";
    public const String CsrfFailed = "CSRF_FAILED";
    public const String NotFound = "NOT_FOUND";
    public const String DuplicateName = "DUPLICATE_NAME";
    public const String DuplicateEmail = "DUPLICATE_EMAIL";
    public const String VersionConflict = "VERSION_CONFLICT";
    public const String InvalidTransition = "INVALID_TRANSITION";
    public const String NoHomes = "NO_HOMES";
    public const String LastAdmin = "LAST_ADMIN";
    public const String NotRemoved = "NOT_REMOVED";
    public const String AccountLocked = "ACCOUNT_LOCKED";
    public const String TooManyRequests = "TOO_MANY_REQUESTS";
    public const String InternalError = "INTERNAL_ERROR";
}
