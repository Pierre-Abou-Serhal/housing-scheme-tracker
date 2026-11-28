using System.Net.Http.Json;
using Common.Enums;
using Shouldly;
using static housing_scheme_tracker_backend_tests.TestUsers;

namespace housing_scheme_tracker_backend_tests;

/// <summary>
/// Organisation isolation (BRD FR-1.1, NFR-2, TSD §5.6). Each feature adds its key flows here; for now,
/// each signed-in user is scoped to their own organisation.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class OrganisationIsolationTests(TestApiFactory factory)
{
    [Fact]
    public async Task Each_user_is_scoped_to_their_own_organisation()
    {
        (CreatedOrganisation a, SignedIn adminA) = await CreateSignedInAdminAsync(factory);
        (CreatedOrganisation b, SignedIn adminB) = await CreateSignedInAdminAsync(factory);
        SignedIn viewerB = await AddSignedInUserAsync(factory, b.Organisation.Id, Role.Viewer);

        SessionBody meA = (await adminA.Client.GetFromJsonAsync<SessionBody>("/api/v1/auth/me", Json))!;
        SessionBody meB = (await viewerB.Client.GetFromJsonAsync<SessionBody>("/api/v1/auth/me", Json))!;
        TestEndpointsController.WhoAmI whoA = (await adminA.Client.GetFromJsonAsync<TestEndpointsController.WhoAmI>("/api/v1/test/signed-in"))!;
        TestEndpointsController.WhoAmI whoB = (await adminB.Client.GetFromJsonAsync<TestEndpointsController.WhoAmI>("/api/v1/test/signed-in"))!;

        meA.Organisation.Id.ShouldBe(a.Organisation.Id);
        meB.Organisation.Id.ShouldBe(b.Organisation.Id);
        whoA.OrganisationId.ShouldBe(a.Organisation.Id);
        whoB.OrganisationId.ShouldBe(b.Organisation.Id);
        a.Organisation.Id.ShouldNotBe(b.Organisation.Id);
    }

    [Fact]
    public async Task Schemes_of_another_organisation_are_never_listed_totalled_or_returned()
    {
        (_, SignedIn adminA) = await CreateSignedInAdminAsync(factory);
        (_, SignedIn adminB) = await CreateSignedInAdminAsync(factory);
        System.Text.Json.JsonElement schemeA = await TestSchemes.CreateAsync(adminA, TestSchemes.Request("Belongs to A"));

        System.Text.Json.JsonElement listB = await adminB.Client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/v1/schemes");
        using HttpResponseMessage getFromB = await adminB.Client.GetAsync($"/api/v1/schemes/{schemeA.Id()}");

        listB.GetProperty("totalItems").GetInt64().ShouldBe(0);
        listB.GetProperty("summary").GetProperty("totals").GetProperty("totalHomes").GetInt32().ShouldBe(0);

        // Reported as not found, exactly as if it did not exist (FSD §4.8).
        getFromB.StatusCode.ShouldBe(System.Net.HttpStatusCode.NotFound);
        (await ErrorAsync(getFromB)).Code.ShouldBe("NOT_FOUND");
    }
}
