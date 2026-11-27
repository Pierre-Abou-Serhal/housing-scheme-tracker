using housing_scheme_tracker_bal.Abstractions;

namespace housing_scheme_tracker_backend.RequestContext;

/// <summary>
/// Provides <see cref="IRequestContext"/> to the bal from the current HTTP request.
/// </summary>
public sealed class HttpRequestContext(IHttpContextAccessor httpContextAccessor) : IRequestContext
{
    public String TraceId =>
        httpContextAccessor.HttpContext?.TraceIdentifier ?? String.Empty;
}
