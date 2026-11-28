using Common.Constants;
using Common.Contracts.Errors;

namespace Common.Exceptions;

/// <summary>
/// Input breaks one or more validation rules. Returned as 400 <c>VALIDATION_FAILED</c> with every
/// failing field listed (FSD §4.1, §10.2).
/// </summary>
public sealed class ValidationFailedException(IReadOnlyList<FieldError> fields)
    : AppException(ErrorCodes.ValidationFailed, "Some fields are not valid.", fields);
