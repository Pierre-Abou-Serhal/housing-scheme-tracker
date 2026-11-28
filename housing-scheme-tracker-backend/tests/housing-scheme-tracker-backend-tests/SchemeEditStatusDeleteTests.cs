using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Common.Enums;
using housing_scheme_tracker_dal.Documents;
using MongoDB.Driver;
using Shouldly;
using static housing_scheme_tracker_backend_tests.TestUsers;

namespace housing_scheme_tracker_backend_tests;

[Collection(ApiCollection.Name)]
public sealed class SchemeEditStatusDeleteTests(TestApiFactory factory)
{
    private static Object Edit(JsonElement scheme, Int32 marketSaleHomes = 55, String? name = null, Int32? version = null) => new
    {
        name = name ?? scheme.GetProperty("name").GetString(),
        addressLine1 = "12 Wharf Road",
        town = "Leeds",
        postcode = "LS1 4AP",
        tenures = new
        {
            socialRent = new { homes = 20, averageValue = "150000" },
            affordableRent = new { homes = 10, averageValue = "180000" },
            sharedOwnership = new { homes = 15, averageValue = "250000" },
            marketSale = new { homes = marketSaleHomes, averageValue = "320000" },
        },
        version = version ?? scheme.GetProperty("version").GetInt32(),
    };

    private static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> MoveAsync(SignedIn user, JsonElement scheme, String to, String? comment = null) =>
        await Json(await user.PostAsync($"/api/v1/schemes/{scheme.Id()}/status",
            new { toStatus = to, comment, version = scheme.GetProperty("version").GetInt32() }));

    private static String[] Allowed(JsonElement scheme) =>
        scheme.GetProperty("allowedTransitions").EnumerateArray().Select(s => s.GetString()!).ToArray();

    // ---- Editing (FSD §5.6, §4.5) ----

    [Fact]
    public async Task Editing_recalculates_the_figures_bumps_the_version_and_records_only_what_changed()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement scheme = await TestSchemes.CreateAsync(admin, TestSchemes.Request("Before"));

        JsonElement edited = await Json(await admin.PutAsync($"/api/v1/schemes/{scheme.Id()}", Edit(scheme, marketSaleHomes: 75, name: "After")));

        edited.GetProperty("name").GetString().ShouldBe("After");
        edited.GetProperty("version").GetInt32().ShouldBe(2);
        edited.GetProperty("metrics").GetProperty("totalHomes").GetInt32().ShouldBe(120);
        edited.GetProperty("metrics").GetProperty("totalGdv").GetString().ShouldBe("32550000.00");
        edited.GetProperty("status").GetString().ShouldBe("APPRAISAL");

        AuditEventDocument updated = await AuditEvents(factory)
            .Find(e => e.EntityId == scheme.Id() && e.Action == AuditAction.SchemeUpdated).SingleAsync();
        updated.Changes.Select(c => (c.Field, c.OldValue, c.NewValue)).ShouldBe(
        [
            ("name", "Before", "After"),
            ("tenures.marketSale.homes", "55", "75"),
        ], ignoreOrder: true);
        updated.EntityLabel.ShouldBe("After");
    }

    [Fact]
    public async Task A_save_that_changes_nothing_records_nothing_and_keeps_the_version()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement scheme = await TestSchemes.CreateAsync(admin);

        JsonElement saved = await Json(await admin.PutAsync($"/api/v1/schemes/{scheme.Id()}", Edit(scheme)));

        saved.GetProperty("version").GetInt32().ShouldBe(1);
        (await AuditEvents(factory).CountDocumentsAsync(e => e.EntityId == scheme.Id())).ShouldBe(1);
    }

    [Fact]
    public async Task A_stale_version_is_refused_so_one_users_changes_never_overwrite_anothers()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement opened = await TestSchemes.CreateAsync(admin);
        await Json(await admin.PutAsync($"/api/v1/schemes/{opened.Id()}", Edit(opened, marketSaleHomes: 60)));

        using HttpResponseMessage stale = await admin.PutAsync($"/api/v1/schemes/{opened.Id()}", Edit(opened, marketSaleHomes: 99));

        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ErrorDetail error = await ErrorAsync(stale);
        error.Code.ShouldBe("VERSION_CONFLICT");
        error.Message.ShouldStartWith("Someone else has changed this scheme since you opened it.");
        JsonElement current = await admin.Client.GetFromJsonAsync<JsonElement>($"/api/v1/schemes/{opened.Id()}");
        current.GetProperty("tenures").GetProperty("marketSale").GetProperty("homes").GetInt32().ShouldBe(60);
    }

    [Fact]
    public async Task Renaming_to_another_schemes_name_is_refused_but_keeping_your_own_is_fine()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        await TestSchemes.CreateAsync(admin, TestSchemes.Request("Taken"));
        JsonElement mine = await TestSchemes.CreateAsync(admin, TestSchemes.Request("Mine"));

        using HttpResponseMessage clash = await admin.PutAsync($"/api/v1/schemes/{mine.Id()}", Edit(mine, name: "TAKEN"));
        clash.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ErrorAsync(clash)).Fields!.ShouldHaveSingleItem().Rule.ShouldBe("V-03");

        await Json(await admin.PutAsync($"/api/v1/schemes/{mine.Id()}", Edit(mine, name: "MINE")));
    }

    [Fact]
    public async Task Complete_and_Dropped_schemes_can_still_be_edited()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement scheme = await TestSchemes.CreateAsync(admin);
        scheme = await MoveAsync(admin, scheme, "DROPPED");

        JsonElement edited = await Json(await admin.PutAsync($"/api/v1/schemes/{scheme.Id()}", Edit(scheme, name: "Corrected")));

        edited.GetProperty("name").GetString().ShouldBe("Corrected");
        edited.GetProperty("status").GetString().ShouldBe("DROPPED");
    }

    [Fact]
    public async Task Viewers_cannot_edit_change_status_or_delete_and_see_no_status_moves()
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        SignedIn viewer = await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Viewer);
        JsonElement scheme = await TestSchemes.CreateAsync(admin);

        JsonElement seen = await viewer.Client.GetFromJsonAsync<JsonElement>($"/api/v1/schemes/{scheme.Id()}");
        Allowed(seen).ShouldBeEmpty();
        (await viewer.PutAsync($"/api/v1/schemes/{scheme.Id()}", Edit(scheme))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await viewer.PostAsync($"/api/v1/schemes/{scheme.Id()}/status", new { toStatus = "PLANNING", version = 1 })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await viewer.DeleteAsync($"/api/v1/schemes/{scheme.Id()}?version=1")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    // ---- Status changes (FSD §4.3) ----

    [Fact]
    public async Task A_scheme_moves_through_its_lifecycle_with_a_comment_recorded()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement scheme = await TestSchemes.CreateAsync(admin);
        Allowed(scheme).ShouldBe(["PLANNING", "ON_HOLD", "DROPPED"]);

        scheme = await MoveAsync(admin, scheme, "PLANNING");
        scheme = await MoveAsync(admin, scheme, "APPRAISAL", "Planning refused");
        scheme = await MoveAsync(admin, scheme, "PLANNING");
        scheme = await MoveAsync(admin, scheme, "ON_SITE");
        Allowed(scheme).ShouldBe(["PLANNING", "COMPLETE", "ON_HOLD", "DROPPED"]);
        scheme = await MoveAsync(admin, scheme, "COMPLETE");

        scheme.GetProperty("status").GetString().ShouldBe("COMPLETE");
        scheme.GetProperty("version").GetInt32().ShouldBe(6);
        Allowed(scheme).ShouldBeEmpty();

        AuditEventDocument refused = await AuditEvents(factory)
            .Find(e => e.EntityId == scheme.Id() && e.Action == AuditAction.StatusChanged && e.Comment != null).SingleAsync();
        refused.Comment.ShouldBe("Planning refused");
        refused.Changes.ShouldHaveSingleItem().OldValue.ShouldBe("PLANNING");
        refused.Changes.Single().NewValue.ShouldBe("APPRAISAL");
    }

    [Fact]
    public async Task On_hold_remembers_where_from_and_resumes_there()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement scheme = await TestSchemes.CreateAsync(admin);
        scheme = await MoveAsync(admin, scheme, "PLANNING");

        scheme = await MoveAsync(admin, scheme, "ON_HOLD");
        scheme.GetProperty("onHoldFromStatus").GetString().ShouldBe("PLANNING");
        Allowed(scheme).ShouldBe(["PLANNING", "DROPPED"]);

        scheme = await MoveAsync(admin, scheme, "PLANNING");
        scheme.GetProperty("status").GetString().ShouldBe("PLANNING");
        scheme.GetProperty("onHoldFromStatus").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Theory]
    [InlineData("ON_SITE")]
    [InlineData("COMPLETE")]
    public async Task Skipping_stages_is_refused(String to)
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement scheme = await TestSchemes.CreateAsync(admin);

        using HttpResponseMessage response = await admin.PostAsync($"/api/v1/schemes/{scheme.Id()}/status", new { toStatus = to, version = 1 });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await ErrorAsync(response)).Code.ShouldBe("INVALID_TRANSITION");
    }

    [Fact]
    public async Task Final_statuses_cannot_be_left()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement scheme = await MoveAsync(admin, await TestSchemes.CreateAsync(admin), "DROPPED");

        using HttpResponseMessage response = await admin.PostAsync($"/api/v1/schemes/{scheme.Id()}/status", new { toStatus = "APPRAISAL", version = 2 });

        (await ErrorAsync(response)).Code.ShouldBe("INVALID_TRANSITION");
    }

    [Fact]
    public async Task A_scheme_with_no_homes_cannot_be_completed()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement scheme = await TestSchemes.CreateAsync(admin, TestSchemes.Request(tenures: new { }));
        scheme = await MoveAsync(admin, scheme, "PLANNING");
        scheme = await MoveAsync(admin, scheme, "ON_SITE");
        Allowed(scheme).ShouldContain("COMPLETE");

        using HttpResponseMessage response = await admin.PostAsync($"/api/v1/schemes/{scheme.Id()}/status", new { toStatus = "COMPLETE", version = 3 });

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await ErrorAsync(response)).Code.ShouldBe("NO_HOMES");
    }

    [Fact]
    public async Task A_status_change_from_a_stale_page_is_refused()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement opened = await TestSchemes.CreateAsync(admin);
        await MoveAsync(admin, opened, "PLANNING");

        using HttpResponseMessage response = await admin.PostAsync($"/api/v1/schemes/{opened.Id()}/status", new { toStatus = "DROPPED", version = 1 });

        (await ErrorAsync(response)).Code.ShouldBe("VERSION_CONFLICT");
    }

    [Fact]
    public async Task A_comment_over_500_characters_is_refused()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement scheme = await TestSchemes.CreateAsync(admin);

        using HttpResponseMessage response = await admin.PostAsync($"/api/v1/schemes/{scheme.Id()}/status",
            new { toStatus = "PLANNING", comment = new String('x', 501), version = 1 });

        (await ErrorAsync(response)).Fields!.ShouldHaveSingleItem().Field.ShouldBe("comment");
    }

    // ---- Delete (FSD §4.4) ----

    [Fact]
    public async Task Admins_can_delete_keeping_the_history_and_freeing_the_name()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement scheme = await MoveAsync(admin, await TestSchemes.CreateAsync(admin, TestSchemes.Request("Short Lived")), "PLANNING");

        (await admin.DeleteAsync($"/api/v1/schemes/{scheme.Id()}?version=2")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await admin.Client.GetAsync($"/api/v1/schemes/{scheme.Id()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        List<AuditEventDocument> history = await AuditEvents(factory).Find(e => e.EntityId == scheme.Id()).ToListAsync();
        history.Select(e => e.Action).ShouldBe([AuditAction.SchemeCreated, AuditAction.StatusChanged, AuditAction.SchemeDeleted], ignoreOrder: true);
        AuditEventDocument deleted = history.Single(e => e.Action == AuditAction.SchemeDeleted);
        deleted.Changes.ShouldContain(c => c.Field == "status" && c.OldValue == "PLANNING" && c.NewValue == null);
        deleted.Changes.ShouldContain(c => c.Field == "name" && c.OldValue == "Short Lived");

        await TestSchemes.CreateAsync(admin, TestSchemes.Request("Short Lived"));
    }

    [Fact]
    public async Task Editors_cannot_delete_and_a_stale_or_missing_version_is_refused()
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        SignedIn editor = await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Editor);
        JsonElement scheme = await TestSchemes.CreateAsync(admin);

        (await editor.DeleteAsync($"/api/v1/schemes/{scheme.Id()}?version=1")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ErrorAsync(await admin.DeleteAsync($"/api/v1/schemes/{scheme.Id()}?version=7"))).Code.ShouldBe("VERSION_CONFLICT");
        (await ErrorAsync(await admin.DeleteAsync($"/api/v1/schemes/{scheme.Id()}"))).Code.ShouldBe("BAD_REQUEST");
    }

    // ---- Isolation (TSD §5.6) ----

    [Fact]
    public async Task Another_organisations_scheme_cannot_be_edited_moved_or_deleted()
    {
        (_, SignedIn adminA) = await CreateSignedInAdminAsync(factory);
        (_, SignedIn adminB) = await CreateSignedInAdminAsync(factory);
        JsonElement schemeA = await TestSchemes.CreateAsync(adminA);

        (await adminB.PutAsync($"/api/v1/schemes/{schemeA.Id()}", Edit(schemeA))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminB.PostAsync($"/api/v1/schemes/{schemeA.Id()}/status", new { toStatus = "PLANNING", version = 1 })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminB.DeleteAsync($"/api/v1/schemes/{schemeA.Id()}?version=1")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        JsonElement unchanged = await adminA.Client.GetFromJsonAsync<JsonElement>($"/api/v1/schemes/{schemeA.Id()}");
        unchanged.GetProperty("version").GetInt32().ShouldBe(1);
    }
}
