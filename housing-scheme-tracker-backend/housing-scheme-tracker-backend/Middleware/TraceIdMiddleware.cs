using System.Diagnostics;

namespace housing_scheme_tracker_backend.Middleware;

/// <summary>
/// Makes the request's W3C activity ID the single trace identifier used everywhere, and adds it
/// to every response as <c>X-Trace-Id</c> (FSD §10.1.1, TSD §6.1).
/// Must be the first middleware in the pipeline.
/// </summary>
public sealed class TraceIdMiddleware(RequestDelegate next)
{
    public const String HeaderName = "X-Trace-Id";

    public Task InvokeAsync(HttpContext context)
    {
        // ASP.NET Core starts an Activity per request and continues an incoming `traceparent`.
        if (Activity.Current?.Id is { } activityId)
        {
            context.TraceIdentifier = activityId;
        }

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = context.TraceIdentifier;
            return Task.CompletedTask;
        });

        return next(context);
    }
}
