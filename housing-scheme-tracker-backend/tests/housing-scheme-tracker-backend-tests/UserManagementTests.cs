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
public sealed class UserManagementTests(TestApiFactory factory)
{
    private static String NewEmail() => $"new.{Guid.NewGuid():N}@acme-homes.test";

    private static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<(Guid Id, String Email, String TemporaryPassword)> AddAsync(SignedIn admin, String role = "EDITOR")
    {
        String email = NewEmail();
        JsonElement added = await Json(await admin.PostAsync("/api/v1/users", new { name = "Jo Bloggs", email, role }));
        return (added.GetProperty("user").GetProperty("id").GetGuid(), email, added.GetProperty("temporaryPassword").GetString()!);
    }

    private Task<List<AuditEventDocument>> EventsFor(Guid userId) =>
        AuditEvents(factory).Find(e => e.EntityId == userId).SortBy(e => e.OccurredAt).ToListAsync();

    [Fact]
    public async Task Admins_add_users_with_a_temporary_password_shown_once()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        String email = NewEmail();

        using HttpResponseMessage response = await admin.PostAsync("/api/v1/users", new { name = " Jo Bloggs ", email = email.ToUpperInvariant(), role = "VIEWER" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        JsonElement added = await response.Content.ReadFromJsonAsync<JsonElement>();
        added.GetProperty("user").GetProperty("name").GetString().ShouldBe("Jo Bloggs");
        added.GetProperty("user").GetProperty("email").GetString().ShouldBe(email);
        added.GetProperty("user").GetProperty("role").GetString().ShouldBe("VIEWER");
        added.GetProperty("temporaryPassword").GetString()!.Length.ShouldBe(16);

        // The new user must choose a new password at first sign-in.
        SignedIn newUser = await SignInAsync(factory, email, added.GetProperty("temporaryPassword").GetString()!);
        newUser.Session.User.MustChangePassword.ShouldBeTrue();

        AuditEventDocument audited = (await EventsFor(newUser.Session.User.Id)).ShouldHaveSingleItem();
        audited.Action.ShouldBe(AuditAction.UserAdded);
        audited.ActorName.ShouldBe("Alex Morgan");
    }

    [Fact]
    public async Task Adding_checks_the_fields_and_that_the_email_is_not_used_even_by_a_removed_user()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);

        ErrorDetail invalid = await ErrorAsync(await admin.PostAsync("/api/v1/users", new { name = "", email = "nope" }));
        invalid.Code.ShouldBe("VALIDATION_FAILED");
        invalid.Fields!.Select(f => f.Field).ShouldBe(["name", "email", "role"]);

        (Guid removedId, String email, _) = await AddAsync(admin);
        (await admin.DeleteAsync($"/api/v1/users/{removedId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using HttpResponseMessage duplicate = await admin.PostAsync("/api/v1/users", new { name = "Again", email, role = "VIEWER" });
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ErrorAsync(duplicate)).Message.ShouldBe("A user with this email address already exists.");
    }

    [Theory]
    [InlineData(Role.Editor)]
    [InlineData(Role.Viewer)]
    public async Task Only_Admins_can_manage_users(Role role)
    {
        (CreatedOrganisation organisation, _) = await CreateSignedInAdminAsync(factory);
        SignedIn user = await AddSignedInUserAsync(factory, organisation.Organisation.Id, role);

        (await user.Client.GetAsync("/api/v1/users")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await user.PostAsync("/api/v1/users", new { name = "X", email = NewEmail(), role = "ADMIN" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Changing_a_role_takes_effect_and_is_recorded()
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        SignedIn viewer = await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Viewer);

        JsonElement changed = await Json(await admin.SendPatchAsync($"/api/v1/users/{viewer.Session.User.Id}", new { role = "EDITOR" }));

        changed.GetProperty("role").GetString().ShouldBe("EDITOR");
        (await viewer.Client.GetAsync("/api/v1/test/editor")).StatusCode.ShouldBe(HttpStatusCode.OK);
        AuditEventDocument audited = (await EventsFor(viewer.Session.User.Id)).Single(e => e.Action == AuditAction.RoleChanged);
        audited.Changes.ShouldHaveSingleItem().OldValue.ShouldBe("VIEWER");
        audited.Changes.Single().NewValue.ShouldBe("EDITOR");
    }

    [Fact]
    public async Task The_last_Admin_cannot_be_demoted_or_removed_but_can_be_once_there_is_another()
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        Guid adminId = admin.Session.User.Id;

        ErrorDetail demote = await ErrorAsync(await admin.SendPatchAsync($"/api/v1/users/{adminId}", new { role = "EDITOR" }));
        demote.Code.ShouldBe("LAST_ADMIN");
        demote.Message.ShouldBe("Your organisation must have at least one Admin.");
        (await ErrorAsync(await admin.DeleteAsync($"/api/v1/users/{adminId}"))).Code.ShouldBe("LAST_ADMIN");
        (await EventsFor(adminId)).Count.ShouldBe(1);   // only USER_ADDED: the refused changes left nothing

        await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Admin);

        // With a second Admin, this one may remove themselves; their session then ends.
        (await admin.DeleteAsync($"/api/v1/users/{adminId}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await admin.Client.GetAsync("/api/v1/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Removing_ends_the_users_sessions_and_restoring_gives_back_their_role_with_a_new_temporary_password()
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        SignedIn editor = await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Editor);
        Guid id = editor.Session.User.Id;

        (await admin.DeleteAsync($"/api/v1/users/{id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await editor.Client.GetAsync("/api/v1/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        JsonElement listed = await admin.Client.GetFromJsonAsync<JsonElement>("/api/v1/users");
        listed.GetProperty("items").EnumerateArray().ShouldNotContain(u => u.GetProperty("id").GetGuid() == id);
        JsonElement withRemoved = await admin.Client.GetFromJsonAsync<JsonElement>("/api/v1/users?includeRemoved=true");
        withRemoved.GetProperty("items").EnumerateArray().Single(u => u.GetProperty("id").GetGuid() == id)
            .GetProperty("state").GetString().ShouldBe("REMOVED");

        JsonElement restored = await Json(await admin.PostAsync($"/api/v1/users/{id}/restore"));
        restored.GetProperty("user").GetProperty("role").GetString().ShouldBe("EDITOR");
        restored.GetProperty("user").GetProperty("state").GetString().ShouldBe("ACTIVE");

        using HttpClient client = factory.CreateClient();
        (await SignInRawAsync(client, editor.Session.User.Email, Password)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        SignedIn back = await SignInAsync(factory, editor.Session.User.Email, restored.GetProperty("temporaryPassword").GetString()!);
        back.Session.User.MustChangePassword.ShouldBeTrue();

        (await EventsFor(id)).Select(e => e.Action).ShouldBe([AuditAction.UserRemoved, AuditAction.UserRestored]);
        (await ErrorAsync(await admin.PostAsync($"/api/v1/users/{id}/restore"))).Code.ShouldBe("NOT_REMOVED");
    }

    [Fact]
    public async Task Resetting_a_password_unlocks_the_account_and_ends_the_users_sessions_without_recording_the_password()
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        SignedIn editor = await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Editor);
        using HttpClient client = factory.CreateClient();
        for (Int32 attempt = 0; attempt < 5; attempt++)
        {
            await SignInRawAsync(client, editor.Session.User.Email, "wrong-password");
        }

        (await SignInRawAsync(client, editor.Session.User.Email, Password)).StatusCode.ShouldBe(HttpStatusCode.Locked);

        JsonElement reset = await Json(await admin.PostAsync($"/api/v1/users/{editor.Session.User.Id}/reset-password"));
        String temporary = reset.GetProperty("temporaryPassword").GetString()!;

        (await editor.Client.GetAsync("/api/v1/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await SignInRawAsync(client, editor.Session.User.Email, temporary)).StatusCode.ShouldBe(HttpStatusCode.OK);

        AuditEventDocument audited = (await EventsFor(editor.Session.User.Id)).Single(e => e.Action == AuditAction.PasswordReset);
        audited.Changes.ShouldBeEmpty();
        factory.ReadLogs().ShouldNotContain(temporary);
    }

    [Fact]
    public async Task Another_organisations_users_are_never_listed_or_changed()
    {
        (_, SignedIn adminA) = await CreateSignedInAdminAsync(factory);
        (CreatedOrganisation b, SignedIn adminB) = await CreateSignedInAdminAsync(factory);
        SignedIn viewerB = await AddSignedInUserAsync(factory, b.Organisation.Id, Role.Viewer);

        JsonElement listA = await adminA.Client.GetFromJsonAsync<JsonElement>("/api/v1/users?includeRemoved=true");
        listA.GetProperty("items").GetArrayLength().ShouldBe(1);

        Guid target = viewerB.Session.User.Id;
        (await adminA.SendPatchAsync($"/api/v1/users/{target}", new { role = "ADMIN" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminA.DeleteAsync($"/api/v1/users/{target}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await adminA.PostAsync($"/api/v1/users/{target}/reset-password")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await viewerB.Client.GetAsync("/api/v1/auth/me")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
