namespace housing_scheme_tracker_bal.Abstractions;

/// <summary>
/// Information about the HTTP request being handled, provided by the API layer.
/// </summary>
public interface IRequestContext
{
    /// <summary>
    /// Trace identifier of the request, as returned in the <c>X-Trace-Id</c> header (FSD §10.1.1).
    /// </summary>
    String TraceId { get; }
}
