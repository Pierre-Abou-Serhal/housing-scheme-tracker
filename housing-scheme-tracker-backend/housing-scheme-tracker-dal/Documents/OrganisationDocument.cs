using MongoDB.Bson.Serialization.Attributes;

namespace housing_scheme_tracker_dal.Documents;

/// <summary>A housing developer using the application (FSD §3.2, TSD §4.2).</summary>
public sealed class OrganisationDocument
{
    [BsonId]
    public Guid Id { get; set; }

    public String Name { get; set; } = String.Empty;

    /// <summary>Lower-case, hyphenated name, used in export file names.</summary>
    public String Slug { get; set; } = String.Empty;

    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Goes up by one with every change to the organisation's users. Writing it inside each user-change
    /// transaction makes concurrent changes conflict, so the last-Admin check cannot be beaten (FSD §4.7).
    /// Missing on older documents, where it counts as 0.
    /// </summary>
    public Int64 UserChangeCount { get; set; }
}
