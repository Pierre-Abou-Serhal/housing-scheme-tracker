using System.Net;
using System.Text.Json;
using Common.Enums;
using housing_scheme_tracker_dal.Documents;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using Shouldly;
using static housing_scheme_tracker_backend_tests.TestUsers;

namespace housing_scheme_tracker_backend_tests;

/// <summary>Changes and their audit events are saved together, or not at all (BRD FR-7.1, TSD §4.5).</summary>
[Collection(ApiCollection.Name)]
public sealed class AuditTransactionTests(TestApiFactory factory)
{
    private IMongoCollection<SchemeDocument> Schemes =>
        factory.Services.GetRequiredService<IMongoDatabase>().GetCollection<SchemeDocument>(Collections.Schemes);

    [Fact]
    public async Task Creating_a_scheme_records_SCHEME_CREATED_with_the_request_trace_id()
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);

        using HttpResponseMessage response = await admin.PostAsync("/api/v1/schemes", TestSchemes.Request("Audited Scheme"));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        Guid schemeId = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Id();

        AuditEventDocument created = await AuditEvents(factory).Find(e => e.EntityId == schemeId).SingleAsync();

        created.Action.ShouldBe(AuditAction.SchemeCreated);
        created.EntityType.ShouldBe(AuditEntityType.Scheme);
        created.OrganisationId.ShouldBe(organisation.Organisation.Id);
        created.ActorUserId.ShouldBe(admin.Session.User.Id);
        created.ActorName.ShouldBe("Alex Morgan");
        created.EntityLabel.ShouldBe("Audited Scheme");
        created.TraceId.ShouldBe(response.Headers.GetValues("X-Trace-Id").Single());
        created.Changes.ShouldContain(c => c.Field == "tenures.marketSale.averageValue" && c.NewValue == "320000.00");
    }

    [Fact]
    public async Task A_refused_scheme_leaves_neither_the_scheme_nor_an_audit_event()
    {
        (CreatedOrganisation organisation, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        await TestSchemes.CreateAsync(admin, TestSchemes.Request("Only Once"));
        Int64 eventsBefore = await AuditEvents(factory).CountDocumentsAsync(e => e.OrganisationId == organisation.Organisation.Id);

        using HttpResponseMessage duplicate = await admin.PostAsync("/api/v1/schemes", TestSchemes.Request("only once"));

        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Schemes.CountDocumentsAsync(s => s.OrganisationId == organisation.Organisation.Id)).ShouldBe(1);
        (await AuditEvents(factory).CountDocumentsAsync(e => e.OrganisationId == organisation.Organisation.Id)).ShouldBe(eventsBefore);
    }

    [Fact]
    public async Task Stored_figures_match_the_calculation()
    {
        (_, SignedIn admin) = await CreateSignedInAdminAsync(factory);
        JsonElement created = await TestSchemes.CreateAsync(admin);

        SchemeDocument stored = await Schemes.Find(s => s.Id == created.Id()).SingleAsync();

        stored.Metrics.TotalHomes.ShouldBe(100);
        stored.Metrics.TotalGdv.ShouldBe(26_150_000m);
        stored.Metrics.AffordablePercentHomes.ShouldBe(45m);
        stored.Metrics.Gdv.MarketSale.ShouldBe(17_600_000m);
        stored.SearchText.ShouldContain("ls14ap");
        stored.Status.ShouldBe(SchemeStatus.Appraisal);
    }
}
