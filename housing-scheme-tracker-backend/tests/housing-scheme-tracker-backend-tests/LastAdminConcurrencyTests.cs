using System.Net;
using Common.Enums;
using housing_scheme_tracker_dal.Documents;
using housing_scheme_tracker_dal.Stores;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using Shouldly;
using static housing_scheme_tracker_backend_tests.TestUsers;

namespace housing_scheme_tracker_backend_tests;

/// <summary>
/// The last-Admin rule (FSD §4.7, BRD FR-1.6) under concurrent changes. Each transaction reads from its
/// own snapshot, so two Admins demoted at the same moment would each still count the other. Every user
/// change therefore also writes the organisation document, which makes concurrent changes conflict.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class LastAdminConcurrencyTests(TestApiFactory factory)
{
    private IMongoClient Client => factory.Services.GetRequiredService<IMongoClient>();

    private OrganisationStore Organisations => factory.Services.GetRequiredService<OrganisationStore>();

    private static readonly UpdateDefinition<UserDocument> MakeEditor = Builders<UserDocument>.Update.Set(u => u.Role, Role.Editor);

    private Task<Int64> ActiveAdminsAsync(Guid organisationId) =>
        Users(factory).CountDocumentsAsync(u => u.OrganisationId == organisationId && u.State == UserState.Active && u.Role == Role.Admin);

    /// <summary>An organisation with exactly two active Admins.</summary>
    private async Task<(Guid OrganisationId, SignedIn First, SignedIn Second)> TwoAdminsAsync()
    {
        (CreatedOrganisation organisation, SignedIn first) = await CreateSignedInAdminAsync(factory);
        SignedIn second = await AddSignedInUserAsync(factory, organisation.Organisation.Id, Role.Admin);
        (await ActiveAdminsAsync(organisation.Organisation.Id)).ShouldBe(2);
        return (organisation.Organisation.Id, first, second);
    }

    [Fact]
    public async Task Without_a_shared_write_two_snapshot_transactions_can_each_demote_an_admin()
    {
        // Shows the problem the fix exists for, with the steps in a fixed order: both counts see one other
        // Admin, both commit, and none is left.
        (Guid organisationId, SignedIn first, SignedIn second) = await TwoAdminsAsync();
        UserStore users = factory.Services.GetRequiredService<UserStore>();

        using IClientSessionHandle one = await Client.StartSessionAsync();
        using IClientSessionHandle two = await Client.StartSessionAsync();
        one.StartTransaction();
        two.StartTransaction();

        (await users.UpdateAsync(one, organisationId, first.Session.User.Id, MakeEditor)).ShouldBeTrue();
        (await users.UpdateAsync(two, organisationId, second.Session.User.Id, MakeEditor)).ShouldBeTrue();
        (await users.CountActiveAdminsAsync(one, organisationId)).ShouldBe(1);
        (await users.CountActiveAdminsAsync(two, organisationId)).ShouldBe(1);
        await one.CommitTransactionAsync();
        await two.CommitTransactionAsync();

        (await ActiveAdminsAsync(organisationId)).ShouldBe(0);
    }

    [Fact]
    public async Task With_the_shared_write_the_second_concurrent_change_conflicts_and_is_retried()
    {
        (Guid organisationId, _, _) = await TwoAdminsAsync();

        using IClientSessionHandle one = await Client.StartSessionAsync();
        using IClientSessionHandle two = await Client.StartSessionAsync();
        one.StartTransaction();
        two.StartTransaction();

        (await Organisations.RecordUserChangeAsync(one, organisationId)).ShouldBeTrue();
        MongoException conflict = await Should.ThrowAsync<MongoException>(() => Organisations.RecordUserChangeAsync(two, organisationId));

        // A transient error: WithTransactionAsync runs the second change again, after the first commits.
        conflict.HasErrorLabel("TransientTransactionError").ShouldBeTrue();
        await one.AbortTransactionAsync();
    }

    [Fact]
    public async Task Admins_demoting_each_other_at_the_same_moment_never_leave_the_organisation_without_an_admin()
    {
        for (Int32 round = 0; round < 8; round++)
        {
            (Guid organisationId, SignedIn first, SignedIn second) = await TwoAdminsAsync();

            HttpResponseMessage[] responses = await Task.WhenAll(
                first.SendPatchAsync($"/api/v1/users/{second.Session.User.Id}", new { role = "EDITOR" }),
                second.SendPatchAsync($"/api/v1/users/{first.Session.User.Id}", new { role = "EDITOR" }));

            // One demotion succeeds. The other is refused: LAST_ADMIN (422), or 403 if its sender had already
            // been demoted when the request was checked.
            responses.Count(response => response.StatusCode == HttpStatusCode.OK).ShouldBe(1, $"round {round}");
            responses.Select(response => response.StatusCode)
                .ShouldContain(status => status == HttpStatusCode.UnprocessableEntity || status == HttpStatusCode.Forbidden);
            (await ActiveAdminsAsync(organisationId)).ShouldBe(1, $"round {round}");

            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task An_admin_removing_the_other_while_being_removed_keeps_one_admin()
    {
        for (Int32 round = 0; round < 8; round++)
        {
            (Guid organisationId, SignedIn first, SignedIn second) = await TwoAdminsAsync();

            HttpResponseMessage[] responses = await Task.WhenAll(
                first.DeleteAsync($"/api/v1/users/{second.Session.User.Id}"),
                second.DeleteAsync($"/api/v1/users/{first.Session.User.Id}"));

            responses.Count(response => response.StatusCode == HttpStatusCode.NoContent).ShouldBe(1, $"round {round}");
            (await ActiveAdminsAsync(organisationId)).ShouldBe(1, $"round {round}");

            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }
}
