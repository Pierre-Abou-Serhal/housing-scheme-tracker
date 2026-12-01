using Common.Constants;
using Common.Contracts.Errors;
using Common.Contracts.Users;
using Common.Enums;
using Common.Exceptions;
using Common.Settings;
using housing_scheme_tracker_bal.Abstractions;
using housing_scheme_tracker_bal.Users;
using housing_scheme_tracker_dal;
using housing_scheme_tracker_dal.Documents;
using housing_scheme_tracker_dal.Stores;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace housing_scheme_tracker_bal.Services;

/// <summary>
/// User management for Admins (FSD §4.7, §5.9, §6.4, §6.6, §6.8; BRD FR-1.4, FR-1.5, FR-1.6, FR-1.2a).
/// Every change is saved in one transaction with its audit event (FSD §3.7). Temporary passwords are
/// returned once and never stored or recorded.
/// </summary>
public sealed class UserService(
    Dal dal,
    UserStore users,
    OrganisationStore organisations,
    AuditEventStore auditEvents,
    AuditService audit,
    PasswordHashing hashing,
    ICurrentUser currentUser,
    IOptions<AuthSettings> settings,
    TimeProvider time)
{
    public async Task<UserListResponse> ListAsync(Boolean includeRemoved, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        List<UserDocument> found = await users.ListAsync(currentUser.OrganisationId, includeRemoved, cancellationToken);
        return new UserListResponse(found.Select(ToResponse).ToList());
    }

    /// <summary>Adds a user with a temporary password they must replace at first sign-in (FSD §6.4).</summary>
    public async Task<TemporaryPasswordResponse> AddAsync(AddUserRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureAdmin();

        String name = request.Name?.Trim() ?? String.Empty;
        String email = EmailAddress.Normalise(request.Email);

        List<FieldError> errors = [];
        if (name.Length == 0)
        {
            errors.Add(new FieldError("name", FieldRules.Required, "Enter the user's name."));
        }
        else if (name.Length > UserLimits.NameMaxLength)
        {
            errors.Add(new FieldError("name", FieldRules.MaxLength, $"Name must be {UserLimits.NameMaxLength} characters or fewer."));
        }

        if (!EmailAddress.IsValid(email))
        {
            errors.Add(new FieldError("email", FieldRules.Email, "Enter a valid email address."));
        }

        if (request.Role is null)
        {
            errors.Add(new FieldError("role", FieldRules.Required, "Choose a role."));
        }

        if (errors.Count > 0)
        {
            throw new ValidationFailedException(errors);
        }

        // Removed users count too: they may be restored (FSD §4.7, S-5).
        if (await users.FindByEmailAsync(email, cancellationToken) is not null)
        {
            throw new DuplicateEmailException();
        }

        DateTime now = time.GetUtcNow().UtcDateTime;
        (String temporaryPassword, DateTime expiresAt) = NewTemporaryPassword(now);
        Role role = request.Role!.Value;

        UserDocument user = new()
        {
            Id = Guid.NewGuid(),
            OrganisationId = currentUser.OrganisationId,
            Name = name,
            Email = email,
            Role = role,
            State = UserState.Active,
            PasswordHash = hashing.Hash(temporaryPassword),
            SecurityStamp = SecurityStamp.New(),
            MustChangePassword = true,
            TemporaryPasswordExpiresAt = expiresAt,
            CreatedAt = now,
            UpdatedAt = now,
        };

        AuditEventDocument added = Event(user, AuditAction.UserAdded,
            [("name", null, user.Name), ("email", null, user.Email), ("role", null, Code(role))]);

        try
        {
            await dal.RunInTransactionAsync(async (session, token) =>
            {
                await users.InsertAsync(session, user, token);
                await auditEvents.InsertAsync(session, added, token);
                return true;
            }, cancellationToken);
        }
        catch (Exception exception) when (Dal.IsDuplicateKey(exception, UserStore.EmailIndex))
        {
            throw new DuplicateEmailException();
        }

        return new TemporaryPasswordResponse(ToResponse(user), temporaryPassword, Utc(expiresAt));
    }

    /// <summary>Changes a role. Refused if it would leave the organisation without an Admin (FSD §4.7).</summary>
    public async Task<UserResponse> ChangeRoleAsync(Guid id, ChangeRoleRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureAdmin();
        Role role = request.Role ?? throw FieldValidation.Field("role", FieldRules.Required, "Choose a role.");

        UserDocument user = await ActiveUserAsync(id, cancellationToken);
        if (user.Role == role)
        {
            return ToResponse(user);
        }

        AuditEventDocument changed = Event(user, AuditAction.RoleChanged, [("role", Code(user.Role), Code(role))]);

        await ChangeAsync(user, Builders<UserDocument>.Update.Set(u => u.Role, role), changed, cancellationToken);

        user.Role = role;
        return ToResponse(user);
    }

    /// <summary>
    /// Removes a user: they can no longer sign in, and all their sessions end, but their name stays in the
    /// history (FSD §4.7). An Admin may remove themselves unless they are the last Admin.
    /// </summary>
    public async Task RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        UserDocument user = await ActiveUserAsync(id, cancellationToken);

        AuditEventDocument removed = Event(user, AuditAction.UserRemoved, [("state", "ACTIVE", "REMOVED")]);

        await ChangeAsync(
            user,
            Builders<UserDocument>.Update
                .Set(u => u.State, UserState.Removed)
                .Set(u => u.SecurityStamp, SecurityStamp.New()),
            removed,
            cancellationToken);
    }

    /// <summary>
    /// Restores a removed user with the role they had, and a new temporary password; their old password
    /// no longer works (FSD §4.7, §6.8).
    /// </summary>
    public async Task<TemporaryPasswordResponse> RestoreAsync(Guid id, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        UserDocument user = await users.GetAsync(currentUser.OrganisationId, id, cancellationToken) ?? throw UserNotFound();
        if (user.State != UserState.Removed)
        {
            throw new NotRemovedException();
        }

        DateTime now = time.GetUtcNow().UtcDateTime;
        (String temporaryPassword, DateTime expiresAt) = NewTemporaryPassword(now);
        AuditEventDocument restored = Event(user, AuditAction.UserRestored, [("state", "REMOVED", "ACTIVE")]);

        await ChangeAsync(user, TemporaryPasswordUpdate(temporaryPassword, expiresAt, now).Set(u => u.State, UserState.Active), restored, cancellationToken);

        user.State = UserState.Active;
        return new TemporaryPasswordResponse(ToResponse(user), temporaryPassword, Utc(expiresAt));
    }

    /// <summary>
    /// Resets a forgotten password (FSD §6.6): a new temporary password, the account unlocked, and all the
    /// user's sessions ended. The password itself is never recorded.
    /// </summary>
    public async Task<TemporaryPasswordResponse> ResetPasswordAsync(Guid id, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        UserDocument user = await ActiveUserAsync(id, cancellationToken);

        DateTime now = time.GetUtcNow().UtcDateTime;
        (String temporaryPassword, DateTime expiresAt) = NewTemporaryPassword(now);
        AuditEventDocument reset = Event(user, AuditAction.PasswordReset, []);

        await ChangeAsync(user, TemporaryPasswordUpdate(temporaryPassword, expiresAt, now), reset, cancellationToken);

        return new TemporaryPasswordResponse(ToResponse(user), temporaryPassword, Utc(expiresAt));
    }

    /// <summary>
    /// Applies one change and its audit event in a transaction, then checks the organisation still has an
    /// active Admin; if not, the whole change is undone (BRD FR-1.6).
    /// </summary>
    /// <remarks>
    /// Each transaction reads from its own snapshot, so two Admins demoting or removing each other at the same
    /// moment would each still count the other and both commit, leaving no Admin. To prevent that, every change
    /// first writes the organisation document. Concurrent changes then conflict, the driver retries the later
    /// one (<c>WithTransactionAsync</c> retries transient errors), and the retry counts the committed change
    /// and stops with <c>LAST_ADMIN</c>.
    /// </remarks>
    private async Task ChangeAsync(
        UserDocument user, UpdateDefinition<UserDocument> update, AuditEventDocument auditEvent, CancellationToken cancellationToken)
    {
        UpdateDefinition<UserDocument> stamped = update.Set(u => u.UpdatedAt, time.GetUtcNow().UtcDateTime);

        await dal.RunInTransactionAsync(async (session, token) =>
        {
            // First, so concurrent changes in the organisation conflict before anything is counted.
            if (!await organisations.RecordUserChangeAsync(session, user.OrganisationId, token))
            {
                throw UserNotFound();
            }

            if (!await users.UpdateAsync(session, user.OrganisationId, user.Id, stamped, token))
            {
                throw UserNotFound();
            }

            if (await users.CountActiveAdminsAsync(session, user.OrganisationId, token) == 0)
            {
                throw new LastAdminException();
            }

            await auditEvents.InsertAsync(session, auditEvent, token);
            return true;
        }, cancellationToken);
    }

    private UpdateDefinition<UserDocument> TemporaryPasswordUpdate(String temporaryPassword, DateTime expiresAt, DateTime now) =>
        Builders<UserDocument>.Update
            .Set(u => u.PasswordHash, hashing.Hash(temporaryPassword))
            .Set(u => u.SecurityStamp, SecurityStamp.New())
            .Set(u => u.MustChangePassword, true)
            .Set(u => u.TemporaryPasswordExpiresAt, expiresAt)
            .Set(u => u.FailedSignInCount, 0)
            .Set(u => u.LockedUntil, null)
            .Set(u => u.UpdatedAt, now);

    private (String Password, DateTime ExpiresAt) NewTemporaryPassword(DateTime now) =>
        (TemporaryPassword.Generate(), now.AddHours(settings.Value.TemporaryPasswordHours));

    /// <summary>An active user of the organisation. Removed users are only restored, not otherwise changed.</summary>
    private async Task<UserDocument> ActiveUserAsync(Guid id, CancellationToken cancellationToken)
    {
        UserDocument user = await users.GetAsync(currentUser.OrganisationId, id, cancellationToken) ?? throw UserNotFound();
        return user.State == UserState.Active
            ? user
            : throw new BadRequestException("This user has been removed. Restore them first.");
    }

    private AuditEventDocument Event(
        UserDocument user, AuditAction action, IEnumerable<(String Field, String? OldValue, String? NewValue)> changes) =>
        audit.Event(user.OrganisationId, currentUser.UserId, currentUser.Name, AuditEntityType.User, user.Id, user.Name, action, changes);

    private void EnsureAdmin()
    {
        if (currentUser.Role != Role.Admin)
        {
            throw new ForbiddenException();
        }
    }

    private static NotFoundException UserNotFound() => new("This user could not be found.");

    private static String Code(Role role) => System.Text.Json.JsonNamingPolicy.SnakeCaseUpper.ConvertName(role.ToString());

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static UserResponse ToResponse(UserDocument user) =>
        new(user.Id, user.Name, user.Email, user.Role, user.State, Utc(user.CreatedAt));
}
