using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Common.Enums;
using housing_scheme_tracker_dal.Documents;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using Shouldly;

namespace housing_scheme_tracker_backend_tests;

/// <summary>Helpers that create schemes through the real API.</summary>
public static class TestSchemes
{
    /// <summary>The BRD §10 worked example's tenure mix.</summary>
    public static Object WorkedExampleTenures => new
    {
        socialRent = new { homes = 20, averageValue = "150000" },
        affordableRent = new { homes = 10, averageValue = "180000" },
        sharedOwnership = new { homes = 15, averageValue = "250000" },
        marketSale = new { homes = 55, averageValue = "320000" },
    };

    public static Object Request(String? name = null, Object? tenures = null) => new
    {
        name = name ?? $"Scheme {Guid.NewGuid():N}"[..20],
        addressLine1 = "12 Wharf Road",
        town = "Leeds",
        postcode = "ls14ap",
        tenures = tenures ?? WorkedExampleTenures,
    };

    /// <summary>Creates a scheme and returns its JSON.</summary>
    public static async Task<JsonElement> CreateAsync(TestUsers.SignedIn user, Object? request = null)
    {
        using HttpResponseMessage response = await user.PostAsync("/api/v1/schemes", request ?? Request());
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>Sets a status straight in the database (status changes arrive with a later feature).</summary>
    public static Task SetStatusAsync(TestApiFactory factory, Guid schemeId, SchemeStatus status) =>
        factory.Services.GetRequiredService<IMongoDatabase>()
            .GetCollection<SchemeDocument>(Collections.Schemes)
            .UpdateOneAsync(s => s.Id == schemeId, Builders<SchemeDocument>.Update.Set(s => s.Status, status));

    public static Guid Id(this JsonElement scheme) => scheme.GetProperty("id").GetGuid();
}
