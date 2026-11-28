using System.Reflection;
using System.Text.Json;
using System.Threading.RateLimiting;
using Common.Constants;
using Common.Serialization;
using Common.Settings;
using housing_scheme_tracker_backend.Controllers;
using housing_scheme_tracker_backend.Security;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using housing_scheme_tracker_bal;
using housing_scheme_tracker_bal.Abstractions;
using housing_scheme_tracker_bal.Services;
using housing_scheme_tracker_backend.Middleware;
using housing_scheme_tracker_backend.OpenApi;
using housing_scheme_tracker_backend.RequestContext;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using System.Globalization;
using Serilog;
using Serilog.Events;

// The chiseled runtime image has no shell or curl, so health checks run the API itself in this
// mode (TSD §8.1): `--healthcheck` for liveness (Docker), `--healthcheck ready` for readiness
// including MongoDB (the deploy step, TSD §9.3).
if (args is ["--healthcheck", ..])
{
    return await RunHealthCheckAsync(args is [_, "ready"] ? "/health/ready" : "/health/live");
}

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

String version =
    Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
    ?? "0.0.0";

// ---- Logging (TSD §6.2): readable text to the console and to rotated files in /logs ----
// Every line starts with the time, level and trace ID, so a request can be followed with one search.
const String logTemplate =
    "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] [{TraceId}] {SourceContext}{NewLine}" +
    "    {Message:lj}{NewLine}{Exception}";

builder.Services.Configure<LoggingSettings>(builder.Configuration.GetSection(LoggingSettings.SectionName));
builder.Services.AddSerilog((services, logger) =>
{
    LoggingSettings settings =
        builder.Configuration.GetSection(LoggingSettings.SectionName).Get<LoggingSettings>() ?? new LoggingSettings();

    logger
        .ReadFrom.Configuration(builder.Configuration)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Environment", builder.Environment.EnvironmentName)
        .Enrich.WithProperty("Version", version)
        .WriteTo.Console(outputTemplate: logTemplate, formatProvider: CultureInfo.InvariantCulture)
        .WriteTo.File(
            settings.FilePath,
            outputTemplate: logTemplate,
            formatProvider: CultureInfo.InvariantCulture,
            rollingInterval: RollingInterval.Day,
            rollOnFileSizeLimit: true,
            fileSizeLimitBytes: settings.FileSizeLimitMb * 1024L * 1024L,
            retainedFileCountLimit: settings.RetainedFileCount);
}, preserveStaticLogger: true);

// ---- Services ----
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IRequestContext, HttpRequestContext>();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.Configure<OperatorSettings>(builder.Configuration.GetSection(OperatorSettings.SectionName));
builder.Services.AddBal(builder.Configuration);

// Sessions, CSRF and permissions (TSD §5.1 to §5.4).
builder.Services.AddSessionCookies(builder.Configuration, builder.Environment);
builder.Services.AddAuthorization(Policies.Configure);

// Sign-in attempts per IP address (TSD §5.1).
RateLimitSettings rateLimits =
    builder.Configuration.GetSection(RateLimitSettings.SectionName).Get<RateLimitSettings>() ?? new RateLimitSettings();
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy(AuthController.SignInRateLimit, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = rateLimits.SignInPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
    options.OnRejected = (context, _) => new ValueTask(ErrorResponses.WriteAsync(
        context.HttpContext, ErrorCodes.TooManyRequests, "Too many attempts. Wait a minute and try again."));
});

// Trust X-Forwarded-For and X-Forwarded-Proto from Caddy only (TSD §5.5).
ForwardedHeadersSettings forwarded =
    builder.Configuration.GetSection(ForwardedHeadersSettings.SectionName).Get<ForwardedHeadersSettings>()
    ?? new ForwardedHeadersSettings();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (String network in forwarded.KnownNetworks.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
    }
});

builder.Services
    .AddControllers(options =>
    {
        options.Filters.Add<PasswordChangeRequiredFilter>();
        options.Filters.Add<CsrfFilter>();
    })
    .AddJsonOptions(options => JsonDefaults.Apply(options.JsonSerializerOptions))
    .ConfigureApiBehaviorOptions(options =>
        options.InvalidModelStateResponseFactory = context =>
            new ObjectResult(ErrorResponses.Body(context.HttpContext, ErrorCodes.BadRequest, "The request is not valid."))
            {
                StatusCode = StatusCodes.Status400BadRequest,
            });

builder.Services.AddApiDocs();
builder.Services
    .AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("mongo", tags: ["ready"]);

WebApplication app = builder.Build();

// ---- Pipeline ----
app.UseForwardedHeaders();
app.UseMiddleware<TraceIdMiddleware>();
app.UseSerilogRequestLogging(options =>
{
    // This host's own logger, not Serilog's global one (which another host could close).
    options.Logger = app.Services.GetRequiredService<Serilog.ILogger>();

    options.EnrichDiagnosticContext = (diagnostics, httpContext) =>
        diagnostics.Set("RequestId", httpContext.TraceIdentifier);

    // Successful health probes (Docker checks every 15 s) are Debug, so they don't flood the log.
    options.GetLevel = (httpContext, _, exception) =>
        exception is not null || httpContext.Response.StatusCode >= StatusCodes.Status500InternalServerError
            ? LogEventLevel.Error
            : httpContext.Request.Path.StartsWithSegments("/health") && httpContext.Response.StatusCode < 400
                ? LogEventLevel.Debug
                : LogEventLevel.Information;
});
app.UseMiddleware<PayloadLoggingMiddleware>();
app.UseMiddleware<ErrorHandlingMiddleware>();

app.UseApiDocs();

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();

// Health checks (TSD §6.4). Blocked from the internet by Caddy.
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
    ResponseWriter = WriteHealthAsync,
}).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResponseWriter = WriteHealthAsync,
}).AllowAnonymous();

await app.RunAsync();
return 0;

static Task WriteHealthAsync(HttpContext context, HealthReport report)
{
    context.Response.ContentType = "application/json; charset=utf-8";
    context.Response.Headers.CacheControl = "no-store";

    var body = new
    {
        status = report.Status.ToString(),
        checks = report.Entries.ToDictionary(
            entry => entry.Key,
            entry => entry.Value.Status.ToString()),
    };

    return context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonSerializerOptions.Web));
}

static async Task<Int32> RunHealthCheckAsync(String path)
{
    String port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS")?.Split(';')[0] ?? "8080";

    try
    {
        using HttpClient client = new() { Timeout = TimeSpan.FromSeconds(8) };
        using HttpResponseMessage response = await client.GetAsync($"http://localhost:{port}{path}");
        return response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception)
    {
        return 1;
    }
}

/// <summary>Entry point, made visible to the integration tests' WebApplicationFactory.</summary>
public partial class Program;
