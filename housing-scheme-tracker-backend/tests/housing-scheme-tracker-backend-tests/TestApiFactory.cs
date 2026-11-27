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

    private readonly String logDirectory =
        Path.Combine(Path.GetTempPath(), "hst-tests", Guid.NewGuid().ToString("N"));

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
        builder.UseSetting("Logging:FilePath", Path.Combine(logDirectory, "api-.json"));
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<TestApiFactory>
{
    public const String Name = "API";
}
