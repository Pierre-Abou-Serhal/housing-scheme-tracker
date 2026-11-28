using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.MongoDb;

namespace housing_scheme_tracker_backend_tests;

/// <summary>
/// Runs the real API in memory against a real MongoDB 8 replica set in Docker (TSD §10).
/// Shared by every test class in a collection, so MongoDB starts once; tests in a collection run one
/// at a time, so moving the clock in one test cannot disturb another.
/// </summary>
public class TestApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    /// <summary>The operator key the test API accepts (only its hash is configured).</summary>
    public const String OperatorKey = "test-operator-key-for-integration-tests";

    private readonly MongoDbContainer mongo = new MongoDbBuilder("mongo:8.0")
        .WithReplicaSet()
        .Build();

    public TestApiFactory()
    {
        // Cookies are Secure, so the test client must talk HTTPS for the session cookie to be sent back.
        ClientOptions.BaseAddress = new Uri("https://localhost");
    }

    /// <summary>The API's clock. Tests move it forward to expire locks, temporary passwords and sessions.</summary>
    public FakeTimeProvider Time { get; } = new(DateTimeOffset.UtcNow);

    /// <summary>Folder holding this test run's API log files.</summary>
    public String LogDirectory { get; } =
        Path.Combine(Path.GetTempPath(), "hst-tests", Guid.NewGuid().ToString("N"));

    /// <summary>Sign-in attempts allowed per minute; high by default so tests are not rate limited.</summary>
    protected virtual Int32 SignInPerMinute => 10_000;

    /// <summary>Everything the API has logged to file so far.</summary>
    public String ReadLogs()
    {
        if (!Directory.Exists(LogDirectory))
        {
            return String.Empty;
        }

        return String.Concat(Directory.GetFiles(LogDirectory, "*.log").Select(path =>
        {
            using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using StreamReader reader = new(stream);
            return reader.ReadToEnd();
        }));
    }

    /// <summary>
    /// Waits until the log file contains <paramref name="text"/> (entries are written just after the
    /// response is sent), then returns everything logged so far.
    /// </summary>
    public async Task<String> WaitForLogsContainingAsync(String text)
    {
        for (Int32 attempt = 0; attempt < 50; attempt++)
        {
            String logs = ReadLogs();
            if (logs.Contains(text, StringComparison.Ordinal))
            {
                return logs;
            }

            await Task.Delay(100);
        }

        return ReadLogs();
    }

    public async Task InitializeAsync() => await mongo.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await mongo.DisposeAsync();
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        String operatorKeyHash = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(OperatorKey)));

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Mongo", mongo.GetConnectionString());
        builder.UseSetting("Mongo:Database", "hst_test");
        builder.UseSetting("Logging:FilePath", Path.Combine(LogDirectory, "api-.log"));
        builder.UseSetting("Operator:ApiKeyHash", operatorKeyHash);
        builder.UseSetting("RateLimit:SignInPerMinute", SignInPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture));

        // Payload logging is on in tests, so the masking of secrets is always exercised.
        builder.UseSetting("Logging:LogPayloads", "true");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);

            // Test-only endpoints for checking permissions (TestEndpointsController).
            services.AddControllers().AddApplicationPart(typeof(TestApiFactory).Assembly);
        });
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<TestApiFactory>
{
    public const String Name = "API";
}
