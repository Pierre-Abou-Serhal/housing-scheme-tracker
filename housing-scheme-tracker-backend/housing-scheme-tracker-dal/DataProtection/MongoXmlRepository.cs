using System.Xml.Linq;
using housing_scheme_tracker_dal.Documents;
using Microsoft.AspNetCore.DataProtection.Repositories;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace housing_scheme_tracker_dal.DataProtection;

/// <summary>
/// Keeps ASP.NET Core Data Protection keys in MongoDB (TSD §4.2), so session cookies and CSRF tokens
/// keep working after the API restarts or is redeployed.
/// </summary>
public sealed class MongoXmlRepository(Dal dal) : IXmlRepository
{
    private IMongoCollection<KeyDocument> Collection => dal.Collection<KeyDocument>(Collections.DataProtectionKeys);

    public IReadOnlyCollection<XElement> GetAllElements() =>
        Collection.Find(FilterDefinition<KeyDocument>.Empty)
            .ToList()
            .Select(key => XElement.Parse(key.Xml))
            .ToList();

    public void StoreElement(XElement element, String friendlyName) =>
        Collection.InsertOne(new KeyDocument { Id = Guid.NewGuid(), FriendlyName = friendlyName, Xml = element.ToString(SaveOptions.DisableFormatting) });

    private sealed class KeyDocument
    {
        [BsonId]
        public Guid Id { get; set; }

        public String FriendlyName { get; set; } = String.Empty;

        public String Xml { get; set; } = String.Empty;
    }
}
