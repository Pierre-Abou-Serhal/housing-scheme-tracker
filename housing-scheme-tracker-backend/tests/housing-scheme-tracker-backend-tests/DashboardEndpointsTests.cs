using System.Net.Http.Json;
using System.Text.Json;
using Common.Enums;
using Shouldly;
using static housing_scheme_tracker_backend_tests.TestUsers;

namespace housing_scheme_tracker_backend_tests;

[Collection(ApiCollection.Name)]
public sealed class DashboardEndpointsTests(TestApiFactory factory)
{
    [Fact]
    public async Task Dashboard_shows_active_headlines_and_charts_without_Dropped()
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        SignedIn viewer = await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Viewer);

        await TestSchemes.CreateAsync(admin);                                                    // Appraisal: 100 homes, £26.15m
        JsonElement complete = await TestSchemes.CreateAsync(admin);
        await TestSchemes.SetStatusAsync(factory, complete.Id(), SchemeStatus.Complete);         // charted, not in headline
        JsonElement dropped = await TestSchemes.CreateAsync(admin);
        await TestSchemes.SetStatusAsync(factory, dropped.Id(), SchemeStatus.Dropped);           // left out entirely

        JsonElement dashboard = await viewer.Client.GetFromJsonAsync<JsonElement>("/api/v1/dashboard");

        JsonElement headline = dashboard.GetProperty("headline");
        headline.GetProperty("activeSchemes").GetInt32().ShouldBe(1);
        headline.GetProperty("totalHomes").GetInt32().ShouldBe(100);
        headline.GetProperty("totalGdv").GetString().ShouldBe("26150000.00");
        headline.GetProperty("affordablePercentHomes").GetString().ShouldBe("45.0000");
        headline.GetProperty("affordablePercentValue").GetString().ShouldBe("32.6960");

        dashboard.GetProperty("byStatus").EnumerateArray().Select(r => r.GetProperty("status").GetString())
            .ShouldBe(["APPRAISAL", "PLANNING", "ON_SITE", "ON_HOLD", "COMPLETE"]);
        JsonElement completeRow = dashboard.GetProperty("byStatus").EnumerateArray().Single(r => r.GetProperty("status").GetString() == "COMPLETE");
        completeRow.GetProperty("byTenure").GetProperty("marketSale").GetProperty("gdv").GetString().ShouldBe("17600000.00");

        dashboard.GetProperty("tenureMix").GetProperty("marketSale").GetProperty("shareOfHomes").GetString().ShouldBe("55.0000");
    }

    [Fact]
    public async Task Dashboard_only_counts_the_users_own_organisation()
    {
        (_, SignedIn adminA) = await CreateSignedInAdminAsync(factory);
        (_, SignedIn adminB) = await CreateSignedInAdminAsync(factory);
        await TestSchemes.CreateAsync(adminA);

        JsonElement dashboardB = await adminB.Client.GetFromJsonAsync<JsonElement>("/api/v1/dashboard");

        dashboardB.GetProperty("headline").GetProperty("activeSchemes").GetInt32().ShouldBe(0);
        dashboardB.GetProperty("headline").GetProperty("affordablePercentHomes").ValueKind.ShouldBe(JsonValueKind.Null);
    }
}
