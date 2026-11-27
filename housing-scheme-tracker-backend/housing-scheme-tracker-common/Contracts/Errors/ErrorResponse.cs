namespace Common.Contracts.Errors;

/// <summary>
/// Body of every error response (FSD §10.2).
/// </summary>
public sealed record ErrorResponse(ErrorBody Error);

public sealed record ErrorBody(
    String Code,
    String Message,
    String TraceId,
    IReadOnlyList<FieldError>? Fields = null);

public sealed record FieldError(String Field, String Rule, String Message);
