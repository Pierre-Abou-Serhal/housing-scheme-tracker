using System.Net;
using System.Net.Http.Json;
using Common.Enums;
using housing_scheme_tracker_dal.Documents;
using MongoDB.Driver;
using Shouldly;
using static housing_scheme_tracker_backend_tests.TestUsers;

namespace housing_scheme_tracker_backend_tests;

[Collection(ApiCollection.Name)]
public sealed class SessionTests(TestApiFactory factory)
{
    [Fact]
    public async Task Without_a_session_calls_are_refused_with_the_FSD_error_body()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/api/v1/auth/me");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        ErrorDetail error = await ErrorAsync(response);
        error.Code.ShouldBe("UNAUTHENTICATED");
        error.TraceId.ShouldBe(response.Headers.GetValues("X-Trace-Id").Single());
    }

    [Fact]
    public async Task Endpoints_without_a_policy_still_require_a_session()
    {
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/api/v1/test/no-policy");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Session_cookie_is_HttpOnly_Secure_and_SameSite_Lax()
    {
        CreatedOrganisation organisation = await CreateOrganisationAsync(factory);
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await SignInRawAsync(client, organisation.Admin.Email, organisation.TemporaryPassword);

        String cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-hst-session=", StringComparison.Ordinal));
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("secure", Case.Insensitive);
        cookie.ShouldContain("samesite=lax", Case.Insensitive);
        cookie.ShouldContain("path=/", Case.Insensitive);
    }

    [Fact]
    public async Task Changes_need_the_CSRF_token()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);

        using HttpResponseMessage without = await admin.Client.PostAsJsonAsync("/api/v1/test/change", new { });
        without.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ErrorAsync(without)).Code.ShouldBe("CSRF_FAILED");

        using HttpResponseMessage with = await admin.PostAsync("/api/v1/test/change");
        with.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_session_ends_after_30_minutes_without_activity_but_activity_keeps_it_going()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);

        factory.Time.Advance(TimeSpan.FromMinutes(20));
        (await admin.Client.GetAsync("/api/v1/test/signed-in")).StatusCode.ShouldBe(HttpStatusCode.OK);

        factory.Time.Advance(TimeSpan.FromMinutes(20));
        (await admin.Client.GetAsync("/api/v1/test/signed-in")).StatusCode.ShouldBe(HttpStatusCode.OK);

        factory.Time.Advance(TimeSpan.FromMinutes(31));
        (await admin.Client.GetAsync("/api/v1/test/signed-in")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Sign_out_ends_the_session()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);

        (await admin.PostAsync("/api/v1/auth/sign-out")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await admin.Client.GetAsync("/api/v1/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Changing_a_password_ends_the_users_other_sessions_but_not_this_one()
    {
        (CreatedOrganisation organisation, SignedIn laptop) = await CreateSignedInAdminAsync(factory);
        SignedIn phone = await SignInAsync(factory, organisation.Admin.Email, Password);

        using HttpResponseMessage changed = await laptop.PostAsync("/api/v1/auth/change-password",
            new { currentPassword = Password, newPassword = "a new and different passphrase" });
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await laptop.Client.GetAsync("/api/v1/test/signed-in")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await phone.Client.GetAsync("/api/v1/test/signed-in")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_role_change_applies_from_the_next_request()
    {
        (CreatedOrganisation organisation, _) = await CreateSignedInAdminAsync(factory);
        SignedIn viewer = await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Viewer);

        (await viewer.Client.GetAsync("/api/v1/test/editor")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await Users(factory).UpdateOneAsync(u => u.Id == viewer.Session.User.Id,
            Builders<UserDocument>.Update.Set(u => u.Role, Role.Editor));

        (await viewer.Client.GetAsync("/api/v1/test/editor")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_removed_user_loses_their_session_and_cannot_sign_in()
    {
        (CreatedOrganisation organisation, _) = await CreateSignedInAdminAsync(factory);
        SignedIn editor = await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Editor);

        await Users(factory).UpdateOneAsync(u => u.Id == editor.Session.User.Id,
            Builders<UserDocument>.Update.Set(u => u.State, UserState.Removed));

        (await editor.Client.GetAsync("/api/v1/test/signed-in")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using HttpClient client = factory.CreateClient();
        (await SignInRawAsync(client, editor.Session.User.Email, Password)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
