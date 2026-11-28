using housing_scheme_tracker_dal.Documents;
using housing_scheme_tracker_dal.Stores;
using MongoDB.Bson;
using MongoDB.Driver;

namespace housing_scheme_tracker_dal.Indexes;

/// <summary>
/// Creates every index the application needs (TSD §4.3). Safe to run on every start: existing indexes
/// with the same name and keys are left as they are.
/// </summary>
public sealed class IndexInitializer(Dal dal)
{
    /// <summary>Case-insensitive comparison, used by the unique name indexes.</summary>
    public static readonly Collation CaseInsensitive = new("en", strength: CollationStrength.Secondary);

    public async Task CreateAsync(CancellationToken cancellationToken = default)
    {
        await dal.Collection<OrganisationDocument>(Collections.Organisations).Indexes.CreateManyAsync(
        [
            new CreateIndexModel<OrganisationDocument>(
                Builders<OrganisationDocument>.IndexKeys.Ascending(o => o.Name),
                new CreateIndexOptions { Name = OrganisationStore.NameIndex, Unique = true, Collation = CaseInsensitive }),
            new CreateIndexModel<OrganisationDocument>(
                Builders<OrganisationDocument>.IndexKeys.Ascending(o => o.Slug),
                new CreateIndexOptions { Name = OrganisationStore.SlugIndex, Unique = true }),
        ], cancellationToken);

        await dal.Collection<UserDocument>(Collections.Users).Indexes.CreateManyAsync(
        [
            new CreateIndexModel<UserDocument>(
                Builders<UserDocument>.IndexKeys.Ascending(u => u.Email),
                new CreateIndexOptions { Name = UserStore.EmailIndex, Unique = true }),
            new CreateIndexModel<UserDocument>(
                Builders<UserDocument>.IndexKeys
                    .Ascending(u => u.OrganisationId).Ascending(u => u.State).Ascending(u => u.Name),
                new CreateIndexOptions { Name = "users_organisation_state_name" }),
        ], cancellationToken);

        await dal.Collection<SchemeDocument>(Collections.Schemes).Indexes.CreateManyAsync(
        [
            new CreateIndexModel<SchemeDocument>(
                Builders<SchemeDocument>.IndexKeys.Ascending(s => s.OrganisationId).Ascending(s => s.Name),
                new CreateIndexOptions { Name = SchemeStore.NameIndex, Unique = true, Collation = CaseInsensitive }),
            new CreateIndexModel<SchemeDocument>(
                Builders<SchemeDocument>.IndexKeys
                    .Ascending(s => s.OrganisationId).Ascending(s => s.Status).Descending(s => s.UpdatedAt),
                new CreateIndexOptions { Name = "schemes_organisation_status_updated" }),
            new CreateIndexModel<SchemeDocument>(
                new BsonDocument { { "organisationId", 1 }, { "status", 1 }, { "metrics.totalGdv", -1 } },
                new CreateIndexOptions { Name = "schemes_organisation_status_gdv" }),
            new CreateIndexModel<SchemeDocument>(
                new BsonDocument { { "organisationId", 1 }, { "status", 1 }, { "metrics.totalHomes", -1 } },
                new CreateIndexOptions { Name = "schemes_organisation_status_homes" }),
            new CreateIndexModel<SchemeDocument>(
                new BsonDocument { { "organisationId", 1 }, { "status", 1 }, { "metrics.affordablePercentHomes", -1 } },
                new CreateIndexOptions { Name = "schemes_organisation_status_affordable" }),
        ], cancellationToken);

        await dal.Collection<AuditEventDocument>(Collections.AuditEvents).Indexes.CreateManyAsync(
        [
            new CreateIndexModel<AuditEventDocument>(
                new BsonDocument { { "organisationId", 1 }, { "entityType", 1 }, { "entityId", 1 }, { "occurredAt", -1 } },
                new CreateIndexOptions { Name = "auditEvents_entity" }),
            new CreateIndexModel<AuditEventDocument>(
                new BsonDocument { { "organisationId", 1 }, { "entityType", 1 }, { "action", 1 }, { "occurredAt", -1 } },
                new CreateIndexOptions { Name = "auditEvents_action" }),
            new CreateIndexModel<AuditEventDocument>(
                Builders<AuditEventDocument>.IndexKeys.Ascending(e => e.TraceId),
                new CreateIndexOptions { Name = "auditEvents_traceId" }),
        ], cancellationToken);
    }
}
