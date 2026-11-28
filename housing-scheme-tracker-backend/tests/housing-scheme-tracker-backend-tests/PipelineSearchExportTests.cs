using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Common.Enums;
using Shouldly;
using static housing_scheme_tracker_backend_tests.TestUsers;

namespace housing_scheme_tracker_backend_tests;

/// <summary>Pipeline search and sorting (FSD §5.4, §10.5) and the CSV export (FSD §6.7, §7, §10.6).</summary>
[Collection(ApiCollection.Name)]
public sealed class PipelineSearchExportTests(TestApiFactory factory)
{
    private static Object Tenures(Int32 social, Int32 market, Int32 marketValue = 300000) => new
    {
        socialRent = new { homes = social, averageValue = social > 0 ? "150000" : null },
        affordableRent = new { homes = 0 },
        sharedOwnership = new { homes = 0 },
        marketSale = new { homes = market, averageValue = market > 0 ? marketValue.ToString() : null },
    };

    private static Object Scheme(String name, String town, String postcode, Int32 social = 10, Int32 market = 10, String? addressLine2 = null) => new
    {
        name,
        addressLine1 = "1 High Street",
        addressLine2,
        town,
        postcode,
        tenures = Tenures(social, market),
    };

    private static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<String[]> NamesAsync(SignedIn user, String query)
    {
        JsonElement list = await Json(await user.Client.GetAsync($"/api/v1/schemes?{query}"));
        return list.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()!).ToArray();
    }

    private void Tick() => factory.Time.Advance(TimeSpan.FromMinutes(1));

    // ---- Search (FSD §5.4) ----

    [Fact]
    public async Task Search_matches_any_part_of_the_name_or_address_ignoring_case_and_postcode_spaces()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        await TestSchemes.CreateAsync(admin, Scheme("Riverside Quarter", "Leeds", "LS1 4AP"));
        await TestSchemes.CreateAsync(admin, Scheme("Canal Basin", "Manchester", "M1 2AB", addressLine2: "Riverbank Works"));
        await TestSchemes.CreateAsync(admin, Scheme("Mill Lane (Phase 1.5)", "York", "YO1 7HH"));

        (await NamesAsync(admin, "q=RIVER&sort=name&order=asc")).ShouldBe(["Canal Basin", "Riverside Quarter"]);
        (await NamesAsync(admin, "q=leeds")).ShouldBe(["Riverside Quarter"]);
        (await NamesAsync(admin, "q=ls14a")).ShouldBe(["Riverside Quarter"]);
        (await NamesAsync(admin, "q=ls1%204a")).ShouldBe(["Riverside Quarter"]);
        (await NamesAsync(admin, "q=%20m1%202ab%20")).ShouldBe(["Canal Basin"]);

        // Search text is matched literally, never as a pattern.
        (await NamesAsync(admin, "q=(phase%201.5)")).ShouldBe(["Mill Lane (Phase 1.5)"]);
        (await NamesAsync(admin, "q=.*")).ShouldBeEmpty();
    }

    [Fact]
    public async Task Totals_cover_every_scheme_matching_the_search_not_just_the_page()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        for (Int32 i = 1; i <= 3; i++)
        {
            await TestSchemes.CreateAsync(admin, Scheme($"Harbour {i}", "Hull", $"HU{i} 1AA", social: 10, market: 30));
        }

        await TestSchemes.CreateAsync(admin, Scheme("Elsewhere", "Bath", "BA1 1AA", social: 100, market: 0));

        JsonElement list = await Json(await admin.Client.GetAsync("/api/v1/schemes?q=harbour&pageSize=2"));

        list.GetProperty("items").GetArrayLength().ShouldBe(2);
        list.GetProperty("totalItems").GetInt64().ShouldBe(3);
        list.GetProperty("totalPages").GetInt32().ShouldBe(2);
        JsonElement summary = list.GetProperty("summary");
        summary.GetProperty("schemeCount").GetInt32().ShouldBe(3);
        summary.GetProperty("totals").GetProperty("totalHomes").GetInt32().ShouldBe(120);
        summary.GetProperty("totals").GetProperty("affordableHomes").GetInt32().ShouldBe(30);
    }

    // ---- Sorting (FSD §5.4, §10.5) ----

    [Fact]
    public async Task Sorting_works_for_every_column_in_both_directions_with_ties_broken_by_name()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement beta = await TestSchemes.CreateAsync(admin, Scheme("beta", "Leeds", "LS1 1AA", social: 0, market: 50));
        Tick();
        JsonElement alpha = await TestSchemes.CreateAsync(admin, Scheme("Alpha", "Leeds", "LS1 1AB", social: 40, market: 10));
        Tick();
        await TestSchemes.CreateAsync(admin, Scheme("Gamma", "Leeds", "LS1 1AC", social: 10, market: 40));
        await TestSchemes.SetStatusAsync(factory, beta.Id(), SchemeStatus.OnHold);
        await TestSchemes.SetStatusAsync(factory, alpha.Id(), SchemeStatus.Planning);

        // Default: last updated, newest first.
        (await NamesAsync(admin, "")).ShouldBe(["Gamma", "Alpha", "beta"]);
        (await NamesAsync(admin, "sort=updatedAt&order=asc")).ShouldBe(["beta", "Alpha", "Gamma"]);

        // Name ignores case.
        (await NamesAsync(admin, "sort=name&order=asc")).ShouldBe(["Alpha", "beta", "Gamma"]);
        (await NamesAsync(admin, "sort=name&order=desc")).ShouldBe(["Gamma", "beta", "Alpha"]);

        // Status uses lifecycle order: Appraisal, Planning, On site, On hold, …
        (await NamesAsync(admin, "sort=status&order=asc")).ShouldBe(["Gamma", "Alpha", "beta"]);
        (await NamesAsync(admin, "sort=status&order=desc")).ShouldBe(["beta", "Alpha", "Gamma"]);

        // Equal total homes (50 each), so name decides, A to Z, in both directions.
        (await NamesAsync(admin, "sort=totalHomes&order=desc")).ShouldBe(["Alpha", "beta", "Gamma"]);
        (await NamesAsync(admin, "sort=affordablePercentHomes&order=desc")).ShouldBe(["Alpha", "Gamma", "beta"]);
        (await NamesAsync(admin, "sort=affordablePercentHomes&order=asc")).ShouldBe(["beta", "Gamma", "Alpha"]);
        (await NamesAsync(admin, "sort=totalGdv&order=asc")).ShouldBe(["Alpha", "Gamma", "beta"]);
    }

    [Theory]
    [InlineData("sort=size")]
    [InlineData("order=up")]
    [InlineData("status=BUILDING")]
    public async Task Unknown_query_values_are_bad_requests_for_the_list_and_the_export(String query)
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);

        (await admin.Client.GetAsync($"/api/v1/schemes?{query}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using HttpResponseMessage export = await admin.Client.GetAsync($"/api/v1/schemes/export?{query}");
        export.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorAsync(export)).Code.ShouldBe("BAD_REQUEST");
    }

    // ---- CSV export (FSD §6.7, §7, §10.6) ----

    [Fact]
    public async Task Export_downloads_every_matching_scheme_in_the_current_order_as_csv()
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        await TestSchemes.CreateAsync(admin, Scheme("Riverside, Phase 2", "Leeds", "LS1 4AP", social: 20, market: 80));
        await TestSchemes.CreateAsync(admin, Scheme("=Formula Court", "Leeds", "LS2 7EW"));
        await TestSchemes.CreateAsync(admin, Scheme("Minster View", "York", "YO1 7HH"));
        SignedIn viewer = await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Viewer);

        using HttpResponseMessage response = await viewer.Client.GetAsync("/api/v1/schemes/export?q=leeds&sort=name&order=desc&page=2&pageSize=1");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/csv");
        response.Content.Headers.ContentType.CharSet.ShouldBe("utf-8");
        String today = DateTime.UtcNow.ToString("yyyy-MM-dd")[..4];
        String fileName = response.Content.Headers.ContentDisposition!.FileName!.Trim('"');
        fileName.ShouldStartWith($"{organisation.Organisation.Slug}_pipeline_{today}");
        fileName.ShouldEndWith(".csv");
        response.Headers.Contains("X-Trace-Id").ShouldBeTrue();

        Byte[] bytes = await response.Content.ReadAsByteArrayAsync();
        bytes.Take(3).ShouldBe(new Byte[] { 0xEF, 0xBB, 0xBF });
        String[] lines = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3).Split("\r\n");

        // Paging is ignored: both Leeds schemes, name Z to A, then the final line ending.
        lines.Length.ShouldBe(4);
        lines[0].ShouldStartWith("Scheme name,Address line 1,Address line 2,Town,Postcode,Status,On hold from,Social rent homes,");
        lines[1].ShouldStartWith("\"Riverside, Phase 2\",1 High Street,,Leeds,LS1 4AP,Appraisal,,20,150000.00,3000000.00,0,0.00,0.00,0,0.00,0.00,80,300000.00,24000000.00,100,27000000.00,20,20.0,11.1,");
        lines[2].ShouldStartWith("'=Formula Court,");
        lines[3].ShouldBe(String.Empty);
    }

    [Fact]
    public async Task Export_contains_only_the_users_organisation_and_follows_the_status_filter()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        (_, SignedIn otherAdmin) = await CreateSignedInAdminAsync(factory);
        JsonElement done = await TestSchemes.CreateAsync(admin, Scheme("Finished Row", "Leeds", "LS1 1AA"));
        await TestSchemes.SetStatusAsync(factory, done.Id(), SchemeStatus.Complete);
        await TestSchemes.CreateAsync(admin, Scheme("Active Row", "Leeds", "LS1 1AB"));
        await TestSchemes.CreateAsync(otherAdmin, Scheme("Other Organisation Row", "Leeds", "LS1 1AC"));

        String active = await admin.Client.GetStringAsync("/api/v1/schemes/export");
        active.ShouldContain("Active Row");
        active.ShouldNotContain("Finished Row");
        active.ShouldNotContain("Other Organisation Row");

        String complete = await admin.Client.GetStringAsync("/api/v1/schemes/export?status=COMPLETE");
        complete.ShouldContain("Finished Row,1 High Street,,Leeds,LS1 1AA,Complete,");
        complete.ShouldNotContain("Active Row");
    }

    [Fact]
    public async Task Export_needs_a_session()
    {
        using HttpClient anonymous = factory.CreateClient();
        (await anonymous.GetAsync("/api/v1/schemes/export")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
