namespace Common.Exceptions;

/// <summary>
/// Base class for every expected business or request failure. Each subclass carries one
/// FSD error code (FSD §10.2); the API maps the code to an HTTP status in one place.
/// </summary>
public abstract class AppException(
    String code,
    String message,
    IReadOnlyList<Contracts.Errors.FieldError>? fields = null)
    : Exception(message)
{
    public String Code { get; } = code;

    public IReadOnlyList<Contracts.Errors.FieldError>? Fields { get; } = fields;
}
