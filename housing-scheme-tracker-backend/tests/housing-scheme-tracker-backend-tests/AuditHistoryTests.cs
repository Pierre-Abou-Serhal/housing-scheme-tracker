using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Common.Enums;
using Shouldly;
using static housing_scheme_tracker_backend_tests.TestUsers;

namespace housing_scheme_tracker_backend_tests;

/// <summary>The scheme History tab and the Admin Audit screen (FSD §5.5, §5.10, §10.5, §10.8).</summary>
[Collection(ApiCollection.Name)]
public sealed class AuditHistoryTests(TestApiFactory factory)
{
    private static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    /// <summary>The test clock stands still; move it on so each event has its own time.</summary>
    private void Tick() => factory.Time.Advance(TimeSpan.FromSeconds(1));

    private static String[] Actions(JsonElement items) =>
        items.EnumerateArray().Select(item => item.GetProperty("action").GetString()!).ToArray();

    private async Task<JsonElement> MoveAsync(SignedIn user, JsonElement scheme, String to, String? comment = null)
    {
        Tick();
        return await Json(await user.PostAsync($"/api/v1/schemes/{scheme.Id()}/status",
            new { toStatus = to, comment, version = scheme.GetProperty("version").GetInt32() }));
    }

    // ---- Scheme history (FSD §5.5, §10.5) ----

    [Fact]
    public async Task Every_role_sees_a_schemes_history_newest_first_one_page_at_a_time()
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement scheme = await TestSchemes.CreateAsync(admin, TestSchemes.Request("History Court"));
        scheme = await MoveAsync(admin, scheme, "PLANNING");
        await MoveAsync(admin, scheme, "ON_HOLD", "Funding paused");
        SignedIn viewer = await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Viewer);

        JsonElement history = await Json(await viewer.Client.GetAsync($"/api/v1/schemes/{scheme.Id()}/history"));

        history.GetProperty("totalItems").GetInt64().ShouldBe(3);
        history.GetProperty("page").GetInt32().ShouldBe(1);
        history.GetProperty("pageSize").GetInt32().ShouldBe(25);
        history.GetProperty("totalPages").GetInt32().ShouldBe(1);
        Actions(history.GetProperty("items")).ShouldBe(["STATUS_CHANGED", "STATUS_CHANGED", "SCHEME_CREATED"]);

        JsonElement latest = history.GetProperty("items")[0];
        latest.GetProperty("actor").GetProperty("name").GetString().ShouldBe("Alex Morgan");
        latest.GetProperty("actor").GetProperty("id").GetGuid().ShouldBe(admin.Session.User.Id);
        latest.GetProperty("comment").GetString().ShouldBe("Funding paused");
        JsonElement change = latest.GetProperty("changes").EnumerateArray().ShouldHaveSingleItem();
        change.GetProperty("field").GetString().ShouldBe("status");
        change.GetProperty("oldValue").GetString().ShouldBe("PLANNING");
        change.GetProperty("newValue").GetString().ShouldBe("ON_HOLD");

        // The trace identifier is stored but never sent (FSD §3.7).
        latest.TryGetProperty("traceId", out _).ShouldBeFalse();

        JsonElement second = await Json(await viewer.Client.GetAsync($"/api/v1/schemes/{scheme.Id()}/history?page=2&pageSize=2"));
        second.GetProperty("totalPages").GetInt32().ShouldBe(2);
        Actions(second.GetProperty("items")).ShouldBe(["SCHEME_CREATED"]);
    }

    [Fact]
    public async Task History_is_not_found_for_deleted_schemes_and_other_organisations_schemes()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        (_, SignedIn otherAdmin) = await CreateSignedInAdminAsync(factory);
        JsonElement scheme = await TestSchemes.CreateAsync(admin);

        (await otherAdmin.Client.GetAsync($"/api/v1/schemes/{scheme.Id()}/history")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await admin.DeleteAsync($"/api/v1/schemes/{scheme.Id()}?version=1")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using HttpResponseMessage deleted = await admin.Client.GetAsync($"/api/v1/schemes/{scheme.Id()}/history");
        deleted.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ErrorAsync(deleted)).Message.ShouldBe("This scheme could not be found.");
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    public async Task History_paging_outside_the_limits_is_a_bad_request(String query)
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement scheme = await TestSchemes.CreateAsync(admin);

        (await admin.Client.GetAsync($"/api/v1/schemes/{scheme.Id()}/history?{query}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.Client.GetAsync($"/api/v1/audit/users?{query}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    // ---- Audit: deleted schemes (FSD §5.10, §10.8) ----

    [Fact]
    public async Task Admins_see_deleted_schemes_with_their_last_details_and_full_history()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement kept = await TestSchemes.CreateAsync(admin, TestSchemes.Request("Kept Gardens"));
        JsonElement first = await TestSchemes.CreateAsync(admin, TestSchemes.Request("First Gone"));
        JsonElement scheme = await TestSchemes.CreateAsync(admin, TestSchemes.Request("Second Gone"));
        scheme = await MoveAsync(admin, scheme, "PLANNING", "Submitted");
        Tick();
        (await admin.DeleteAsync($"/api/v1/schemes/{first.Id()}?version=1")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        Tick();
        (await admin.DeleteAsync($"/api/v1/schemes/{scheme.Id()}?version=2")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        JsonElement list = await Json(await admin.Client.GetAsync("/api/v1/audit/deleted-schemes"));

        list.GetProperty("totalItems").GetInt64().ShouldBe(2);
        JsonElement[] rows = list.GetProperty("items").EnumerateArray().ToArray();
        rows.Select(row => row.GetProperty("name").GetString()).ShouldBe(["Second Gone", "First Gone"]);
        rows[0].GetProperty("schemeId").GetGuid().ShouldBe(scheme.Id());
        rows[0].GetProperty("deletedBy").GetProperty("name").GetString().ShouldBe("Alex Morgan");
        rows.ShouldNotContain(row => row.GetProperty("schemeId").GetGuid() == kept.Id());

        JsonElement detail = await Json(await admin.Client.GetAsync($"/api/v1/audit/deleted-schemes/{scheme.Id()}"));

        JsonElement lastKnown = detail.GetProperty("lastKnown");
        lastKnown.GetProperty("name").GetString().ShouldBe("Second Gone");
        lastKnown.GetProperty("postcode").GetString().ShouldBe(scheme.GetProperty("postcode").GetString());
        lastKnown.GetProperty("status").GetString().ShouldBe("PLANNING");
        lastKnown.GetProperty("metrics").GetProperty("totalHomes").GetInt32()
            .ShouldBe(scheme.GetProperty("metrics").GetProperty("totalHomes").GetInt32());
        lastKnown.GetProperty("metrics").GetProperty("totalGdv").GetString()
            .ShouldBe(scheme.GetProperty("metrics").GetProperty("totalGdv").GetString());
        lastKnown.GetProperty("tenures").GetProperty("marketSale").GetProperty("averageValue").GetString()
            .ShouldBe(scheme.GetProperty("tenures").GetProperty("marketSale").GetProperty("averageValue").GetString());
        Actions(detail.GetProperty("history")).ShouldBe(["SCHEME_DELETED", "STATUS_CHANGED", "SCHEME_CREATED"]);
    }

    [Fact]
    public async Task A_live_scheme_or_another_organisations_deleted_scheme_is_not_found_under_audit()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        (_, SignedIn otherAdmin) = await CreateSignedInAdminAsync(factory);
        JsonElement live = await TestSchemes.CreateAsync(admin);
        JsonElement gone = await TestSchemes.CreateAsync(admin, TestSchemes.Request("Gone Elsewhere"));
        (await admin.DeleteAsync($"/api/v1/schemes/{gone.Id()}?version=1")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await admin.Client.GetAsync($"/api/v1/audit/deleted-schemes/{live.Id()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await otherAdmin.Client.GetAsync($"/api/v1/audit/deleted-schemes/{gone.Id()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        JsonElement otherList = await Json(await otherAdmin.Client.GetAsync("/api/v1/audit/deleted-schemes"));
        otherList.GetProperty("totalItems").GetInt64().ShouldBe(0);
    }

    // ---- Audit: user activity (FSD §5.10, §10.8) ----

    [Fact]
    public async Task Admins_see_user_activity_newest_first_without_scheme_events()
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        await TestSchemes.CreateAsync(admin);
        Tick();
        JsonElement added = await Json(await admin.PostAsync("/api/v1/users",
            new { name = "Jo Bloggs", email = $"jo.{Guid.NewGuid():N}@acme-homes.test", role = "VIEWER" }));
        Guid joId = added.GetProperty("user").GetProperty("id").GetGuid();
        Tick();
        await Json(await admin.SendPatchAsync($"/api/v1/users/{joId}", new { role = "EDITOR" }));
        Tick();
        await Json(await admin.PostAsync($"/api/v1/users/{joId}/reset-password"));

        JsonElement activity = await Json(await admin.Client.GetAsync("/api/v1/audit/users"));

        JsonElement[] items = activity.GetProperty("items").EnumerateArray().ToArray();
        items.ShouldAllBe(item => item.GetProperty("entityType").GetString() == "USER");
        Actions(activity.GetProperty("items")).Take(3).ShouldBe(["PASSWORD_RESET", "ROLE_CHANGED", "USER_ADDED"]);

        JsonElement roleChanged = items[1];
        roleChanged.GetProperty("actor").GetProperty("name").GetString().ShouldBe("Alex Morgan");
        roleChanged.GetProperty("entityId").GetGuid().ShouldBe(joId);
        roleChanged.GetProperty("entityLabel").GetString().ShouldBe("Jo Bloggs");
        JsonElement change = roleChanged.GetProperty("changes").EnumerateArray().ShouldHaveSingleItem();
        (change.GetProperty("oldValue").GetString(), change.GetProperty("newValue").GetString()).ShouldBe(("VIEWER", "EDITOR"));
        items[0].GetProperty("changes").GetArrayLength().ShouldBe(0);

        // The organisation's first Admin was added by the platform operator, which has no user id.
        JsonElement first = items[^1];
        first.GetProperty("action").GetString().ShouldBe("USER_ADDED");
        first.GetProperty("entityId").GetGuid().ShouldBe(organisation.Admin.Id);
        first.GetProperty("actor").GetProperty("name").GetString().ShouldBe("Platform operator");
        first.GetProperty("actor").GetProperty("id").ValueKind.ShouldBe(JsonValueKind.Null);

        (_, SignedIn otherAdmin) = await CreateSignedInAdminAsync(factory);
        JsonElement otherActivity = await Json(await otherAdmin.Client.GetAsync("/api/v1/audit/users"));
        otherActivity.GetProperty("items").EnumerateArray()
            .ShouldNotContain(item => item.GetProperty("entityId").GetGuid() == joId);
    }

    [Theory]
    [InlineData(Role.Editor)]
    [InlineData(Role.Viewer)]
    public async Task Only_admins_can_open_the_audit_screen(Role role)
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement gone = await TestSchemes.CreateAsync(admin);
        (await admin.DeleteAsync($"/api/v1/schemes/{gone.Id()}?version=1")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        SignedIn user = await AddSignedInUserAsync(factory, organisation.Organisation.Id, role);

        (await user.Client.GetAsync("/api/v1/audit/deleted-schemes")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await user.Client.GetAsync($"/api/v1/audit/deleted-schemes/{gone.Id()}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await user.Client.GetAsync("/api/v1/audit/users")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
