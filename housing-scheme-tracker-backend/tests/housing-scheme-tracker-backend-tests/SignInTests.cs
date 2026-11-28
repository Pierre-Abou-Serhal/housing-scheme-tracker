using System.Net;
using System.Net.Http.Json;
using Common.Enums;
using Shouldly;
using static housing_scheme_tracker_backend_tests.TestUsers;

namespace housing_scheme_tracker_backend_tests;

[Collection(ApiCollection.Name)]
public sealed class SignInTests(TestApiFactory factory)
{
    [Fact]
    public async Task Signing_in_with_a_temporary_password_requires_a_new_password_first()
    {
        CreatedOrganisation organisation = await CreateOrganisationAsync(factory);
        SignedIn admin = await SignInAsync(factory, organisation.Admin.Email, organisation.TemporaryPassword);

        admin.Session.User.MustChangePassword.ShouldBeTrue();
        admin.Session.User.Role.ShouldBe(Role.Admin);
        admin.Session.Organisation.Id.ShouldBe(organisation.Organisation.Id);
        admin.Session.CsrfToken.ShouldNotBeNullOrWhiteSpace();

        // Everything except me, change-password and sign-out is refused until then (FSD §4.6).
        using HttpResponseMessage blocked = await admin.Client.GetAsync("/api/v1/test/signed-in");
        blocked.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ErrorAsync(blocked)).Code.ShouldBe("PASSWORD_CHANGE_REQUIRED");

        using HttpResponseMessage me = await admin.Client.GetAsync("/api/v1/auth/me");
        me.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task After_the_forced_change_the_user_can_use_the_app_and_sign_in_with_the_new_password()
    {
        CreatedOrganisation organisation = await CreateOrganisationAsync(factory);
        SignedIn admin = await SignInAsync(factory, organisation.Admin.Email, organisation.TemporaryPassword);

        // The current password may be left out while a temporary password must be replaced.
        using HttpResponseMessage changed = await admin.PostAsync("/api/v1/auth/change-password", new { newPassword = Password });
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // The same session carries on, now without the restriction.
        using HttpResponseMessage allowed = await admin.Client.GetAsync("/api/v1/test/signed-in");
        allowed.StatusCode.ShouldBe(HttpStatusCode.OK);
        SessionBody me = (await admin.Client.GetFromJsonAsync<SessionBody>("/api/v1/auth/me", Json))!;
        me.User.MustChangePassword.ShouldBeFalse();

        using HttpClient other = factory.CreateClient();
        (await SignInRawAsync(other, organisation.Admin.Email, organisation.TemporaryPassword)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await SignInRawAsync(other, organisation.Admin.Email.ToUpperInvariant(), Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_give_the_same_error()
    {
        CreatedOrganisation organisation = await CreateOrganisationAsync(factory);
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage wrongPassword = await SignInRawAsync(client, organisation.Admin.Email, "wrong-password-123");
        using HttpResponseMessage unknownEmail = await SignInRawAsync(client, "nobody@nowhere.test", "wrong-password-123");

        wrongPassword.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknownEmail.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        ErrorDetail first = await ErrorAsync(wrongPassword);
        ErrorDetail second = await ErrorAsync(unknownEmail);
        first.Code.ShouldBe("INVALID_CREDENTIALS");
        first.Message.ShouldBe("Email or password is incorrect.");
        second.Code.ShouldBe(first.Code);
        second.Message.ShouldBe(first.Message);
    }

    [Fact]
    public async Task Five_failures_lock_the_account_for_15_minutes()
    {
        (CreatedOrganisation organisation, _) = await CreateSignedInAdminAsync(factory);
        using HttpClient client = factory.CreateClient();

        for (Int32 attempt = 1; attempt <= 5; attempt++)
        {
            (await SignInRawAsync(client, organisation.Admin.Email, "wrong-password-123")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        // Locked: even the right password is refused (FSD §4.6).
        using HttpResponseMessage locked = await SignInRawAsync(client, organisation.Admin.Email, Password);
        locked.StatusCode.ShouldBe(HttpStatusCode.Locked);
        (await ErrorAsync(locked)).Code.ShouldBe("ACCOUNT_LOCKED");

        factory.Time.Advance(TimeSpan.FromMinutes(14));
        (await SignInRawAsync(client, organisation.Admin.Email, Password)).StatusCode.ShouldBe(HttpStatusCode.Locked);

        factory.Time.Advance(TimeSpan.FromMinutes(2));
        (await SignInRawAsync(client, organisation.Admin.Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_success_resets_the_failure_count()
    {
        (CreatedOrganisation organisation, _) = await CreateSignedInAdminAsync(factory);
        using HttpClient client = factory.CreateClient();

        for (Int32 attempt = 1; attempt <= 4; attempt++)
        {
            await SignInRawAsync(client, organisation.Admin.Email, "wrong-password-123");
        }

        (await SignInRawAsync(client, organisation.Admin.Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SignInRawAsync(client, organisation.Admin.Email, "wrong-password-123")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await SignInRawAsync(client, organisation.Admin.Email, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_temporary_password_expires_after_72_hours()
    {
        CreatedOrganisation organisation = await CreateOrganisationAsync(factory);
        factory.Time.Advance(TimeSpan.FromHours(72) + TimeSpan.FromMinutes(1));

        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage response = await SignInRawAsync(client, organisation.Admin.Email, organisation.TemporaryPassword);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ErrorAsync(response)).Code.ShouldBe("TEMPORARY_PASSWORD_EXPIRED");
    }

    [Fact]
    public async Task Password_rules_are_enforced()
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);

        async Task<FieldDetail> FieldErrorFor(Object body)
        {
            using HttpResponseMessage response = await admin.PostAsync("/api/v1/auth/change-password", body);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            return (await ErrorAsync(response)).Fields!.ShouldHaveSingleItem();
        }

        (await FieldErrorFor(new { newPassword = "Another-Password-1" })).Field.ShouldBe("currentPassword");
        (await FieldErrorFor(new { currentPassword = "wrong", newPassword = "Another-Password-1" })).Message
            .ShouldBe("Your current password is incorrect.");
        (await FieldErrorFor(new { currentPassword = Password, newPassword = "short" })).Rule.ShouldBe("PASSWORD_LENGTH");
        (await FieldErrorFor(new { currentPassword = Password, newPassword = new String('x', 129) })).Rule.ShouldBe("PASSWORD_LENGTH");
        (await FieldErrorFor(new { currentPassword = Password, newPassword = organisation.Admin.Email })).Rule.ShouldBe("PASSWORD_SAME_AS_EMAIL");
        (await FieldErrorFor(new { currentPassword = Password, newPassword = Password })).Rule.ShouldBe("PASSWORD_UNCHANGED");

        using HttpResponseMessage ok = await admin.PostAsync("/api/v1/auth/change-password",
            new { currentPassword = Password, newPassword = "a perfectly good passphrase" });
        ok.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Passwords_never_reach_the_log()
    {
        CreatedOrganisation organisation = await CreateOrganisationAsync(factory);
        SignedIn admin = await SignInAsync(factory, organisation.Admin.Email, organisation.TemporaryPassword);

        String logs = await factory.WaitForLogsContainingAsync(admin.Session.User.Email);

        logs.ShouldContain("HTTP POST /api/v1/auth/sign-in");
        logs.ShouldNotContain(organisation.TemporaryPassword);
        logs.ShouldNotContain(admin.Session.CsrfToken);
    }

    [Fact]
    public async Task Roles_are_sent_in_upper_case()
    {
        CreatedOrganisation organisation = await CreateOrganisationAsync(factory);
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await SignInRawAsync(client, organisation.Admin.Email, organisation.TemporaryPassword);

        (await response.Content.ReadAsStringAsync()).ShouldContain("\"role\":\"ADMIN\"");
    }
}
