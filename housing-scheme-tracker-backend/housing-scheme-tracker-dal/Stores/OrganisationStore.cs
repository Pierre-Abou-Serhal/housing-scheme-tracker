using housing_scheme_tracker_dal.Documents;
using MongoDB.Driver;

namespace housing_scheme_tracker_dal.Stores;

public sealed class OrganisationStore(Dal dal)
{
    public const String NameIndex = "organisations_name";
    public const String SlugIndex = "organisations_slug";

    private IMongoCollection<OrganisationDocument> Collection =>
        dal.Collection<OrganisationDocument>(Collections.Organisations);

    public async Task<OrganisationDocument?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await Collection.Find(organisation => organisation.Id == id).FirstOrDefaultAsync(cancellationToken);

    public async Task<Boolean> SlugExistsAsync(String slug, CancellationToken cancellationToken = default) =>
        await Collection.Find(organisation => organisation.Slug == slug).AnyAsync(cancellationToken);

    public Task InsertAsync(IClientSessionHandle session, OrganisationDocument organisation, CancellationToken cancellationToken = default) =>
        Collection.InsertOneAsync(session, organisation, cancellationToken: cancellationToken);

    /// <summary>
    /// Records, inside a transaction, that the organisation's users are being changed. Every user change
    /// writes this one document, so two concurrent changes in the same organisation conflict: MongoDB only
    /// detects conflicts between writes to the same document. The second transaction then fails with a
    /// transient write conflict and is retried, and sees the first change. Returns <c>false</c> if the
    /// organisation does not exist.
    /// </summary>
    public async Task<Boolean> RecordUserChangeAsync(IClientSessionHandle session, Guid organisationId, CancellationToken cancellationToken = default)
    {
        UpdateResult result = await Collection.UpdateOneAsync(
            session,
            organisation => organisation.Id == organisationId,
            Builders<OrganisationDocument>.Update.Inc(organisation => organisation.UserChangeCount, 1),
            cancellationToken: cancellationToken);

        return result.MatchedCount == 1;
    }
}
