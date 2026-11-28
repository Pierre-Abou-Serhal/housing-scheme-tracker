using Common.Enums;

namespace housing_scheme_tracker_bal.Abstractions;

/// <summary>
/// The signed-in user making the request, provided by the API layer from the session. Services take the
/// organisation from here and never from the request body or URL (TSD §2.2, §5.6).
/// </summary>
public interface ICurrentUser
{
    Guid UserId { get; }

    Guid OrganisationId { get; }

    String Name { get; }

    Role Role { get; }
}
