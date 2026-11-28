using housing_scheme_tracker_dal.Documents;
using MongoDB.Driver;

namespace housing_scheme_tracker_dal.Stores;

/// <summary>
/// Users. Most methods are limited to one organisation (TSD §5.6). The methods without an organisation
/// (<see cref="FindByEmailAsync"/>, <see cref="GetForSessionAsync"/> and the sign-in updates) serve only
/// sign-in and session checks, where the organisation is not known yet or comes from the user itself.
/// </summary>
public sealed class UserStore(Dal dal)
{
    public const String EmailIndex = "users_email";

    private IMongoCollection<UserDocument> Collection => dal.Collection<UserDocument>(Collections.Users);

    // ---- Sign-in and sessions (no organisation yet) ----

    /// <summary>Finds a user by email, which must already be in lower case.</summary>
    public async Task<UserDocument?> FindByEmailAsync(String email, CancellationToken cancellationToken = default) =>
        await Collection.Find(user => user.Email == email).FirstOrDefaultAsync(cancellationToken);

    /// <summary>Loads a user for the per-request session check (TSD §5.2).</summary>
    public async Task<UserDocument?> GetForSessionAsync(Guid id, CancellationToken cancellationToken = default) =>
        await Collection.Find(user => user.Id == id).FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Adds one failed sign-in atomically, and locks the account when the count reaches
    /// <paramref name="threshold"/> (FSD §4.6). Returns the updated user.
    /// </summary>
    public async Task<UserDocument?> RecordFailedSignInAsync(
        Guid id, Int32 threshold, DateTime lockUntil, DateTime now, CancellationToken cancellationToken = default)
    {
        UserDocument? user = await Collection.FindOneAndUpdateAsync(
            Builders<UserDocument>.Filter.Eq(u => u.Id, id),
            Builders<UserDocument>.Update.Inc(u => u.FailedSignInCount, 1).Set(u => u.UpdatedAt, now),
            new FindOneAndUpdateOptions<UserDocument> { ReturnDocument = ReturnDocument.After },
            cancellationToken);

        if (user is not null && user.FailedSignInCount >= threshold)
        {
            await Collection.UpdateOneAsync(
                u => u.Id == id,
                Builders<UserDocument>.Update.Set(u => u.LockedUntil, lockUntil),
                cancellationToken: cancellationToken);
            user.LockedUntil = lockUntil;
        }

        return user;
    }

    /// <summary>Clears the failure count and any lock, after a successful sign-in or an expired lock.</summary>
    public Task ResetFailedSignInsAsync(Guid id, DateTime now, CancellationToken cancellationToken = default) =>
        Collection.UpdateOneAsync(
            u => u.Id == id,
            Builders<UserDocument>.Update
                .Set(u => u.FailedSignInCount, 0)
                .Set(u => u.LockedUntil, null)
                .Set(u => u.UpdatedAt, now),
            cancellationToken: cancellationToken);

    /// <summary>Stores an upgraded hash of the same password (the hasher asked for a rehash).</summary>
    public Task UpdatePasswordHashAsync(Guid id, String passwordHash, CancellationToken cancellationToken = default) =>
        Collection.UpdateOneAsync(
            u => u.Id == id,
            Builders<UserDocument>.Update.Set(u => u.PasswordHash, passwordHash),
            cancellationToken: cancellationToken);

    /// <summary>
    /// Replaces the password and the security stamp, which ends every existing session (FSD §4.6).
    /// </summary>
    public Task SetPasswordAsync(
        Guid id,
        String passwordHash,
        String securityStamp,
        Boolean mustChangePassword,
        DateTime? temporaryPasswordExpiresAt,
        DateTime now,
        CancellationToken cancellationToken = default) =>
        Collection.UpdateOneAsync(
            u => u.Id == id,
            Builders<UserDocument>.Update
                .Set(u => u.PasswordHash, passwordHash)
                .Set(u => u.SecurityStamp, securityStamp)
                .Set(u => u.MustChangePassword, mustChangePassword)
                .Set(u => u.TemporaryPasswordExpiresAt, temporaryPasswordExpiresAt)
                .Set(u => u.FailedSignInCount, 0)
                .Set(u => u.LockedUntil, null)
                .Set(u => u.UpdatedAt, now),
            cancellationToken: cancellationToken);

    // ---- Within one organisation ----

    public Task InsertAsync(IClientSessionHandle session, UserDocument user, CancellationToken cancellationToken = default) =>
        Collection.InsertOneAsync(session, user, cancellationToken: cancellationToken);

    /// <summary>The organisation's users by name; removed users only when asked for (FSD §5.9).</summary>
    public async Task<List<UserDocument>> ListAsync(Guid organisationId, Boolean includeRemoved, CancellationToken cancellationToken = default)
    {
        FilterDefinition<UserDocument> filter = Builders<UserDocument>.Filter.Eq(u => u.OrganisationId, organisationId);
        if (!includeRemoved)
        {
            filter &= Builders<UserDocument>.Filter.Eq(u => u.State, Common.Enums.UserState.Active);
        }

        return await Collection.Find(filter)
            .Sort(Builders<UserDocument>.Sort.Ascending(u => u.Name).Ascending(u => u.Email))
            .ToListAsync(cancellationToken);
    }

    public async Task<UserDocument?> GetAsync(Guid organisationId, Guid id, CancellationToken cancellationToken = default) =>
        await Collection.Find(u => u.OrganisationId == organisationId && u.Id == id).FirstOrDefaultAsync(cancellationToken);

    /// <summary>Active Admins in the organisation, read inside the change's transaction (BRD FR-1.6).</summary>
    public Task<Int64> CountActiveAdminsAsync(IClientSessionHandle session, Guid organisationId, CancellationToken cancellationToken = default) =>
        Collection.CountDocumentsAsync(
            session,
            u => u.OrganisationId == organisationId && u.State == Common.Enums.UserState.Active && u.Role == Common.Enums.Role.Admin,
            cancellationToken: cancellationToken);

    /// <summary>Applies <paramref name="update"/> to one user of the organisation, inside a transaction.</summary>
    public async Task<Boolean> UpdateAsync(
        IClientSessionHandle session,
        Guid organisationId,
        Guid id,
        UpdateDefinition<UserDocument> update,
        CancellationToken cancellationToken = default)
    {
        UpdateResult result = await Collection.UpdateOneAsync(
            session,
            u => u.OrganisationId == organisationId && u.Id == id,
            update,
            cancellationToken: cancellationToken);
        return result.MatchedCount == 1;
    }
}
