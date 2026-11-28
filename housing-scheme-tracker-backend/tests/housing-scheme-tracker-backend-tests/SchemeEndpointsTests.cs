using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Common.Enums;
using Shouldly;
using static housing_scheme_tracker_backend_tests.TestUsers;

namespace housing_scheme_tracker_backend_tests;

[Collection(ApiCollection.Name)]
public sealed class SchemeEndpointsTests(TestApiFactory factory)
{
    [Fact]
    public async Task Creating_a_scheme_returns_it_at_Appraisal_with_the_BRD_figures()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);

        using HttpResponseMessage response = await admin.PostAsync("/api/v1/schemes", TestSchemes.Request("Riverside Quarter"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        JsonElement scheme = await response.Content.ReadFromJsonAsync<JsonElement>();
        response.Headers.Location!.ToString().ShouldEndWith($"/api/v1/schemes/{scheme.Id()}");

        scheme.GetProperty("name").GetString().ShouldBe("Riverside Quarter");
        scheme.GetProperty("postcode").GetString().ShouldBe("LS1 4AP");
        scheme.GetProperty("status").GetString().ShouldBe("APPRAISAL");
        scheme.GetProperty("version").GetInt32().ShouldBe(1);
        scheme.GetProperty("createdBy").GetProperty("name").GetString().ShouldBe("Alex Morgan");

        JsonElement metrics = scheme.GetProperty("metrics");
        metrics.GetProperty("totalHomes").GetInt32().ShouldBe(100);
        metrics.GetProperty("totalGdv").GetString().ShouldBe("26150000.00");
        metrics.GetProperty("affordableHomes").GetInt32().ShouldBe(45);
        metrics.GetProperty("affordablePercentHomes").GetString().ShouldBe("45.0000");
        metrics.GetProperty("affordablePercentValue").GetString().ShouldBe("32.6960");
        metrics.GetProperty("blendedAverageValue").GetString().ShouldBe("261500.00");

        JsonElement social = scheme.GetProperty("tenures").GetProperty("socialRent");
        social.GetProperty("averageValue").GetString().ShouldBe("150000.00");
        social.GetProperty("gdv").GetString().ShouldBe("3000000.00");
        social.GetProperty("shareOfGdv").GetString().ShouldBe("11.4723");
    }

    [Fact]
    public async Task The_scheme_can_be_read_back()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement created = await TestSchemes.CreateAsync(admin);

        JsonElement read = await admin.Client.GetFromJsonAsync<JsonElement>($"/api/v1/schemes/{created.Id()}");

        read.GetProperty("name").GetString().ShouldBe(created.GetProperty("name").GetString());
        read.GetProperty("metrics").GetProperty("totalGdv").GetString().ShouldBe("26150000.00");
    }

    [Fact]
    public async Task Invalid_schemes_are_refused_with_every_failing_field()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);

        using HttpResponseMessage response = await admin.PostAsync("/api/v1/schemes", new
        {
            name = "",
            addressLine1 = "1 Street",
            postcode = "not a postcode",
            tenures = new { marketSale = new { homes = 10 } },
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorDetail error = await ErrorAsync(response);
        error.Code.ShouldBe("VALIDATION_FAILED");
        error.Fields!.Select(f => (f.Field, f.Rule)).ShouldBe(
        [
            ("name", "V-01"),
            ("postcode", "V-08"),
            ("tenures.marketSale.averageValue", "V-11"),
        ]);
    }

    [Fact]
    public async Task A_name_already_used_in_the_organisation_is_refused_ignoring_case()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        await TestSchemes.CreateAsync(admin, TestSchemes.Request("Canal Wharf"));

        using HttpResponseMessage response = await admin.PostAsync("/api/v1/schemes", TestSchemes.Request("  CANAL wharf "));

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ErrorDetail error = await ErrorAsync(response);
        error.Code.ShouldBe("DUPLICATE_NAME");
        FieldDetail field = error.Fields!.ShouldHaveSingleItem();
        field.Field.ShouldBe("name");
        field.Rule.ShouldBe("V-03");
        field.Message.ShouldBe("A scheme called \"CANAL wharf\" already exists.");
    }

    [Fact]
    public async Task The_same_name_may_be_used_by_another_organisation()
    {
        (_, SignedIn adminA) = await CreateSignedInAdminAsync(factory);
        (_, SignedIn adminB) = await CreateSignedInAdminAsync(factory);

        await TestSchemes.CreateAsync(adminA, TestSchemes.Request("Shared Name"));
        await TestSchemes.CreateAsync(adminB, TestSchemes.Request("Shared Name"));
    }

    [Fact]
    public async Task Editors_may_create_schemes_and_Viewers_may_not()
    {
        (CreatedOrganisation organisation, _) = await CreateSignedInAdminAsync(factory);
        SignedIn editor = await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Editor);
        SignedIn viewer = await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Viewer);

        await TestSchemes.CreateAsync(editor);
        using HttpResponseMessage refused = await viewer.PostAsync("/api/v1/schemes", TestSchemes.Request());

        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ErrorAsync(refused)).Code.ShouldBe("FORBIDDEN");
    }

    [Fact]
    public async Task A_status_sent_with_a_new_scheme_is_ignored()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);

        JsonElement scheme = await TestSchemes.CreateAsync(admin, new
        {
            name = "Sneaky Status",
            addressLine1 = "1 Street",
            postcode = "M1 1AE",
            status = "COMPLETE",
            tenures = new { },
        });

        scheme.GetProperty("status").GetString().ShouldBe("APPRAISAL");
    }

    [Fact]
    public async Task The_pipeline_lists_active_schemes_by_default_newest_first()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement first = await TestSchemes.CreateAsync(admin, TestSchemes.Request("First"));
        factory.Time.Advance(TimeSpan.FromSeconds(5));
        JsonElement second = await TestSchemes.CreateAsync(admin, TestSchemes.Request("Second"));
        JsonElement dropped = await TestSchemes.CreateAsync(admin, TestSchemes.Request("Dropped one"));
        await TestSchemes.SetStatusAsync(factory, dropped.Id(), SchemeStatus.Dropped);

        JsonElement list = await admin.Client.GetFromJsonAsync<JsonElement>("/api/v1/schemes");

        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()).ShouldBe(["Second", "First"]);
        list.GetProperty("totalItems").GetInt64().ShouldBe(2);
        list.GetProperty("page").GetInt32().ShouldBe(1);
        list.GetProperty("pageSize").GetInt32().ShouldBe(50);
    }

    [Fact]
    public async Task The_pipeline_can_be_filtered_by_status()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        await TestSchemes.CreateAsync(admin, TestSchemes.Request("Still appraising"));
        JsonElement dropped = await TestSchemes.CreateAsync(admin, TestSchemes.Request("Abandoned"));
        await TestSchemes.SetStatusAsync(factory, dropped.Id(), SchemeStatus.Dropped);

        JsonElement list = await admin.Client.GetFromJsonAsync<JsonElement>("/api/v1/schemes?status=DROPPED&status=complete");

        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()).ShouldBe(["Abandoned"]);
        list.GetProperty("items")[0].GetProperty("status").GetString().ShouldBe("DROPPED");
        list.GetProperty("summary").GetProperty("byStatus").EnumerateArray()
            .Select(r => r.GetProperty("status").GetString()).ShouldBe(["COMPLETE", "DROPPED"]);
    }

    [Fact]
    public async Task An_unknown_status_is_a_bad_request()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);

        using HttpResponseMessage response = await admin.Client.GetAsync("/api/v1/schemes?status=SOMEDAY");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorAsync(response)).Code.ShouldBe("BAD_REQUEST");
    }

    [Fact]
    public async Task Pipeline_totals_cover_every_matching_scheme_and_leave_out_Dropped_by_default()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        await TestSchemes.CreateAsync(admin);                                            // 100 homes, £26.15m, 45 affordable
        JsonElement onSite = await TestSchemes.CreateAsync(admin, TestSchemes.Request(tenures: new
        {
            marketSale = new { homes = 100, averageValue = "200000" },                  // 100 homes, £20m, 0 affordable
        }));
        await TestSchemes.SetStatusAsync(factory, onSite.Id(), SchemeStatus.OnSite);
        JsonElement dropped = await TestSchemes.CreateAsync(admin);
        await TestSchemes.SetStatusAsync(factory, dropped.Id(), SchemeStatus.Dropped);

        JsonElement summary = (await admin.Client.GetFromJsonAsync<JsonElement>("/api/v1/schemes?pageSize=1")).GetProperty("summary");

        summary.GetProperty("schemeCount").GetInt32().ShouldBe(2);
        JsonElement totals = summary.GetProperty("totals");
        totals.GetProperty("totalHomes").GetInt32().ShouldBe(200);
        totals.GetProperty("totalGdv").GetString().ShouldBe("46150000.00");
        totals.GetProperty("affordableHomes").GetInt32().ShouldBe(45);
        totals.GetProperty("affordablePercentHomes").GetString().ShouldBe("22.5000");
        totals.GetProperty("byTenure").GetProperty("marketSale").GetProperty("homes").GetInt32().ShouldBe(155);

        JsonElement onSiteRow = summary.GetProperty("byStatus").EnumerateArray().Single(r => r.GetProperty("status").GetString() == "ON_SITE");
        onSiteRow.GetProperty("schemeCount").GetInt32().ShouldBe(1);
        onSiteRow.GetProperty("totalGdv").GetString().ShouldBe("20000000.00");
    }

    [Fact]
    public async Task Paging_limits_the_items_but_not_the_totals()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        for (Int32 i = 0; i < 3; i++)
        {
            await TestSchemes.CreateAsync(admin);
        }

        JsonElement page2 = await admin.Client.GetFromJsonAsync<JsonElement>("/api/v1/schemes?page=2&pageSize=2");

        page2.GetProperty("items").GetArrayLength().ShouldBe(1);
        page2.GetProperty("totalPages").GetInt32().ShouldBe(2);
        page2.GetProperty("summary").GetProperty("totals").GetProperty("totalHomes").GetInt32().ShouldBe(300);

        (await admin.Client.GetAsync("/api/v1/schemes?pageSize=101")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
