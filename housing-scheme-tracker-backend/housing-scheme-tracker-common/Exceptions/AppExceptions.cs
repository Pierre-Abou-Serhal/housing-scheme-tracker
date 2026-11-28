using Common.Constants;
using Common.Contracts.Errors;

namespace Common.Exceptions;

// One exception per FSD error code (FSD §10.2). The API maps each code to its HTTP status.

public sealed class UnauthenticatedException()
    : AppException(ErrorCodes.Unauthenticated, "Your session has ended. Sign in again to continue.");

public sealed class InvalidCredentialsException()
    : AppException(ErrorCodes.InvalidCredentials, "Email or password is incorrect.");

public sealed class AccountLockedException()
    : AppException(ErrorCodes.AccountLocked,
        "Too many failed attempts. Try again in 15 minutes, or ask an Admin to reset your password.");

public sealed class TemporaryPasswordExpiredException()
    : AppException(ErrorCodes.TemporaryPasswordExpired,
        "Your temporary password has expired. Ask an Admin to reset your password.");

public sealed class ForbiddenException()
    : AppException(ErrorCodes.Forbidden, "You do not have permission to do this.");

public sealed class PasswordChangeRequiredException()
    : AppException(ErrorCodes.PasswordChangeRequired,
        "You signed in with a temporary password. Choose a new password to continue.");

public sealed class CsrfFailedException()
    : AppException(ErrorCodes.CsrfFailed, "Your request could not be verified. Reload the page and try again.");

public sealed class NotFoundException(String message = "This item could not be found.")
    : AppException(ErrorCodes.NotFound, message);

public sealed class DuplicateEmailException()
    : AppException(ErrorCodes.DuplicateEmail, "A user with this email address already exists.");

public sealed class DuplicateNameException(String message, IReadOnlyList<FieldError>? fields = null)
    : AppException(ErrorCodes.DuplicateName, message, fields);

public sealed class TooManyRequestsException()
    : AppException(ErrorCodes.TooManyRequests, "Too many attempts. Wait a minute and try again.");

public sealed class BadRequestException(String message)
    : AppException(ErrorCodes.BadRequest, message);

/// <summary>Helper for one-field validation failures.</summary>
public static class FieldValidation
{
    public static ValidationFailedException Field(String field, String rule, String message) =>
        new([new FieldError(field, rule, message)]);
}

public sealed class InvalidTransitionException(Enums.SchemeStatus from, Enums.SchemeStatus to)
    : AppException(ErrorCodes.InvalidTransition,
        $"A scheme cannot move from {Enums.SchemeStatusExtensions.Label(from)} to {Enums.SchemeStatusExtensions.Label(to)}.");

public sealed class NoHomesException()
    : AppException(ErrorCodes.NoHomes, "Add at least one home before marking the scheme complete.");

public sealed class VersionConflictException()
    : AppException(ErrorCodes.VersionConflict,
        "Someone else has changed this scheme since you opened it. Reload to see the latest version. Your changes have not been saved.");

public sealed class LastAdminException()
    : AppException(ErrorCodes.LastAdmin, "Your organisation must have at least one Admin.");

public sealed class NotRemovedException()
    : AppException(ErrorCodes.NotRemoved, "Only a removed user can be restored.");
