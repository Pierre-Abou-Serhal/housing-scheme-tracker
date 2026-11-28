using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Common.Enums;
using housing_scheme_tracker_bal.Users;
using housing_scheme_tracker_dal.Documents;
using MongoDB.Driver;
using Shouldly;
using static housing_scheme_tracker_backend_tests.TestUsers;

namespace housing_scheme_tracker_backend_tests;

[Collection(ApiCollection.Name)]
public sealed class OperatorEndpointsTests(TestApiFactory factory)
{
    private static Object Request(String unique) => new
    {
        organisationName = $"Riverside Homes {unique}",
        adminName = "Sam Patel",
        adminEmail = $"Sam.Patel.{unique}@Riverside.test",
    };

    [Fact]
    public async Task Without_the_operator_key_the_call_is_refused()
    {
        using HttpClient client = factory.CreateClient();
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/operator/organisations", Request("a"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ErrorAsync(response)).Code.ShouldBe("UNAUTHENTICATED");
    }

    [Fact]
    public async Task With_a_wrong_operator_key_the_call_is_refused()
    {
        using HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-the-key");

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/operator/organisations", Request("b"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Creates_the_organisation_and_its_first_Admin_with_a_temporary_password()
    {
        String unique = Guid.NewGuid().ToString("N")[..8];
        using HttpClient client = OperatorClient(factory);

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/operator/organisations", Request(unique));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.CacheControl?.NoStore.ShouldBeTrue();
        CreatedOrganisation created = (await response.Content.ReadFromJsonAsync<CreatedOrganisation>(Json))!;

        created.Organisation.Slug.ShouldBe($"riverside-homes-{unique}");
        created.Admin.Email.ShouldBe($"sam.patel.{unique}@riverside.test");
        created.Admin.Role.ShouldBe(Role.Admin);
        created.TemporaryPassword.Length.ShouldBe(16);
        created.TemporaryPassword.ShouldAllBe(c => TemporaryPassword.Alphabet.Contains(c));
        created.TemporaryPasswordExpiresAt.ShouldBe(factory.Time.GetUtcNow().AddHours(72), TimeSpan.FromSeconds(5));

        UserDocument stored = await Users(factory).Find(u => u.Id == created.Admin.Id).SingleAsync();
        stored.PasswordHash.ShouldNotContain(created.TemporaryPassword);
        stored.MustChangePassword.ShouldBeTrue();
    }

    [Fact]
    public async Task Records_who_added_the_Admin_with_the_request_trace_id()
    {
        using HttpClient client = OperatorClient(factory);
        using HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/operator/organisations", Request(Guid.NewGuid().ToString("N")[..8]));
        CreatedOrganisation created = (await response.Content.ReadFromJsonAsync<CreatedOrganisation>(Json))!;
        String traceId = response.Headers.GetValues("X-Trace-Id").Single();

        AuditEventDocument added = await AuditEvents(factory).Find(e => e.EntityId == created.Admin.Id).SingleAsync();

        added.Action.ShouldBe(AuditAction.UserAdded);
        added.OrganisationId.ShouldBe(created.Organisation.Id);
        added.ActorName.ShouldBe("Platform operator");
        added.TraceId.ShouldBe(traceId);
        added.Changes.Select(c => c.Field).ShouldBe(["name", "email", "role"]);
    }

    [Fact]
    public async Task An_email_already_used_is_refused()
    {
        CreatedOrganisation first = await CreateOrganisationAsync(factory);
        using HttpClient client = OperatorClient(factory);

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/operator/organisations", new
        {
            organisationName = $"Other {Guid.NewGuid():N}",
            adminName = "Someone",
            adminEmail = first.Admin.Email.ToUpperInvariant(),
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ErrorAsync(response)).Code.ShouldBe("DUPLICATE_EMAIL");
    }

    [Fact]
    public async Task An_organisation_name_already_used_is_refused_ignoring_case()
    {
        CreatedOrganisation first = await CreateOrganisationAsync(factory);
        using HttpClient client = OperatorClient(factory);

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/operator/organisations", new
        {
            organisationName = first.Organisation.Name.ToUpperInvariant(),
            adminName = "Someone",
            adminEmail = $"someone.{Guid.NewGuid():N}@x.test",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ErrorAsync(response)).Code.ShouldBe("DUPLICATE_NAME");
    }

    [Fact]
    public async Task Invalid_input_lists_every_failing_field()
    {
        using HttpClient client = OperatorClient(factory);

        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/operator/organisations", new
        {
            organisationName = " ",
            adminName = "",
            adminEmail = "not-an-email",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ErrorDetail error = await ErrorAsync(response);
        error.Code.ShouldBe("VALIDATION_FAILED");
        error.Fields!.Select(f => f.Field).ShouldBe(["organisationName", "adminName", "adminEmail"]);
    }
}
