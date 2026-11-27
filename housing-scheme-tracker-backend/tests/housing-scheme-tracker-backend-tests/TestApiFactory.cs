using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.MongoDb;

namespace housing_scheme_tracker_backend_tests;

/// <summary>
/// Runs the real API in memory against a real MongoDB 8 replica set in Docker (TSD §10).
/// Shared by every test class in a collection, so MongoDB starts once.
/// </summary>
public sealed class TestApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MongoDbContainer mongo = new MongoDbBuilder("mongo:8.0")
        .WithReplicaSet()
        .Build();

    /// <summary>Folder holding this test run's API log files.</summary>
    public String LogDirectory { get; } =
        Path.Combine(Path.GetTempPath(), "hst-tests", Guid.NewGuid().ToString("N"));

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

    public async Task InitializeAsync() => await mongo.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await mongo.DisposeAsync();
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Mongo", mongo.GetConnectionString());
        builder.UseSetting("Mongo:Database", "hst_test");
        builder.UseSetting("Logging:FilePath", Path.Combine(LogDirectory, "api-.log"));

        // Payload logging is on in tests, so the masking of secrets is always exercised.
        builder.UseSetting("Logging:LogPayloads", "true");
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<TestApiFactory>
{
    public const String Name = "API";
}
