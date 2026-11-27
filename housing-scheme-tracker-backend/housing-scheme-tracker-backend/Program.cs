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
using Serilog;
using Serilog.Formatting.Compact;

// The chiseled runtime image has no shell or curl, so Docker's HEALTHCHECK runs the API
// itself in this mode (TSD §8.1).
if (args is ["--healthcheck"])
{
    return await RunHealthCheckAsync();
}

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

String version =
    Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
    ?? "0.0.0";

// ---- Logging (TSD §6.2): compact JSON to the console and to rotated files in /logs ----
builder.Services.AddSerilog((services, logger) =>
{
    LoggingSettings settings =
        builder.Configuration.GetSection(LoggingSettings.SectionName).Get<LoggingSettings>() ?? new LoggingSettings();

    logger
        .ReadFrom.Configuration(builder.Configuration)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Environment", builder.Environment.EnvironmentName)
        .Enrich.WithProperty("Version", version)
        .WriteTo.Console(new CompactJsonFormatter())
        .WriteTo.File(
            new CompactJsonFormatter(),
            settings.FilePath,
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
});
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

static async Task<Int32> RunHealthCheckAsync()
{
    String port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS")?.Split(';')[0] ?? "8080";

    try
    {
        using HttpClient client = new() { Timeout = TimeSpan.FromSeconds(3) };
        using HttpResponseMessage response = await client.GetAsync($"http://localhost:{port}/health/live");
        return response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception)
    {
        return 1;
    }
}

/// <summary>Entry point, made visible to the integration tests' WebApplicationFactory.</summary>
public partial class Program;
