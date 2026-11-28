using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using Common.Enums;
using housing_scheme_tracker_backend.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shouldly;
using static housing_scheme_tracker_backend_tests.TestUsers;

namespace housing_scheme_tracker_backend_tests;

[Collection(ApiCollection.Name)]
public sealed class AuthorisationPolicyTests(TestApiFactory factory)
{
    /// <summary>TSD §5.3: every action names a policy or is explicitly anonymous.</summary>
    [Fact]
    public void Every_API_action_has_a_policy_or_is_explicitly_anonymous()
    {
        IEnumerable<MethodInfo> actions = typeof(BaseApiController).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(ControllerBase)) && !type.IsAbstract)
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly));

        List<String> missing = actions
            .Where(action =>
            {
                Attribute[] attributes = [.. action.GetCustomAttributes(), .. action.DeclaringType!.GetCustomAttributes()];
                return !attributes.OfType<AllowAnonymousAttribute>().Any()
                       && !attributes.OfType<AuthorizeAttribute>().Any(a => !String.IsNullOrEmpty(a.Policy));
            })
            .Select(action => $"{action.DeclaringType!.Name}.{action.Name}")
            .ToList();

        missing.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(Role.Viewer, "signed-in", HttpStatusCode.OK)]
    [InlineData(Role.Viewer, "editor", HttpStatusCode.Forbidden)]
    [InlineData(Role.Viewer, "admin", HttpStatusCode.Forbidden)]
    [InlineData(Role.Editor, "editor", HttpStatusCode.OK)]
    [InlineData(Role.Editor, "admin", HttpStatusCode.Forbidden)]
    [InlineData(Role.Admin, "editor", HttpStatusCode.OK)]
    [InlineData(Role.Admin, "admin", HttpStatusCode.OK)]
    public async Task Roles_get_the_permissions_in_FSD_section_9(Role role, String endpoint, HttpStatusCode expected)
    {
        (CreatedOrganisation organisation, _) = await CreateSignedInAdminAsync(factory);
        SignedIn user = await AddSignedInUserAsync(factory, organisation.Organisation.Id, role);

        using HttpResponseMessage response = await user.Client.GetAsync($"/api/v1/test/{endpoint}");

        response.StatusCode.ShouldBe(expected);
        if (expected == HttpStatusCode.Forbidden)
        {
            (await ErrorAsync(response)).Code.ShouldBe("FORBIDDEN");
        }
    }

    [Fact]
    public async Task The_operator_key_does_not_open_user_endpoints()
    {
        using HttpClient client = OperatorClient(factory);

        using HttpResponseMessage response = await client.GetAsync("/api/v1/auth/me");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_session_does_not_open_operator_endpoints()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);

        using HttpResponseMessage response = await admin.Client.PostAsJsonAsync("/api/v1/operator/organisations",
            new { organisationName = "Sneaky", adminName = "X", adminEmail = "x@x.test" });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
