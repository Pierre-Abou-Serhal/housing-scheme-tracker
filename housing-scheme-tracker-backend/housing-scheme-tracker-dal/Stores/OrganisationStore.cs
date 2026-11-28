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
}
