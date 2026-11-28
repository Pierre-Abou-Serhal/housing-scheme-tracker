using Common.Enums;
using MongoDB.Bson.Serialization.Attributes;

namespace housing_scheme_tracker_dal.Documents;

/// <summary>A person who signs in (FSD §3.3, TSD §4.2).</summary>
public sealed class UserDocument
{
    [BsonId]
    public Guid Id { get; set; }

    public Guid OrganisationId { get; set; }

    public String Name { get; set; } = String.Empty;

    /// <summary>Lower case; unique across the platform because it is the sign-in name.</summary>
    public String Email { get; set; } = String.Empty;

    public Role Role { get; set; }

    public UserState State { get; set; }

    public String PasswordHash { get; set; } = String.Empty;

    /// <summary>Replaced whenever the password changes or is reset, or the user is removed or restored.
    /// Every session carries it, so changing it ends all sessions (TSD §5.2).</summary>
    public String SecurityStamp { get; set; } = String.Empty;

    public Boolean MustChangePassword { get; set; }

    public DateTime? TemporaryPasswordExpiresAt { get; set; }

    public Int32 FailedSignInCount { get; set; }

    public DateTime? LockedUntil { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
