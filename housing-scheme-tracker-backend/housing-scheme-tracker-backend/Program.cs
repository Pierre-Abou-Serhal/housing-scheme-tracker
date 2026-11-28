using System.Reflection;
using System.Text.Json;
using Common.Settings;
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
});

// ---- Services ----
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IRequestContext, HttpRequestContext>();
builder.Services.AddBal(builder.Configuration);
builder.Services.AddControllers();
builder.Services.AddApiDocs();
builder.Services
    .AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("mongo", tags: ["ready"]);

WebApplication app = builder.Build();

// ---- Pipeline ----
app.UseMiddleware<TraceIdMiddleware>();
app.UseSerilogRequestLogging(options =>
{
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
app.MapControllers();

// Health checks (TSD §6.4). Blocked from the internet by Caddy.
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
    ResponseWriter = WriteHealthAsync,
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
    ResponseWriter = WriteHealthAsync,
});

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
