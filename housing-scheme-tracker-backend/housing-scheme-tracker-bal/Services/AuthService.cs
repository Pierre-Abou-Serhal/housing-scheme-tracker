using Common.Constants;
using Common.Enums;
using Common.Exceptions;
using Common.Settings;
using housing_scheme_tracker_bal.Users;
using housing_scheme_tracker_dal.Documents;
using housing_scheme_tracker_dal.Stores;
using Microsoft.Extensions.Options;

namespace housing_scheme_tracker_bal.Services;

/// <summary>Who signed in: everything the API needs to start a session.</summary>
public sealed record SignedInUser(
    Guid UserId,
    Guid OrganisationId,
    String OrganisationName,
    String Name,
    String Email,
    Role Role,
    Boolean MustChangePassword,
    String SecurityStamp);

/// <summary>A user's current state, checked on every request (TSD §5.2).</summary>
public sealed record SessionState(
    Guid UserId,
    Guid OrganisationId,
    String Name,
    String Email,
    Role Role,
    Boolean MustChangePassword,
    String SecurityStamp);

/// <summary>Sign-in, session checks and changing one's own password (FSD §4.6, §6.1, §6.5).</summary>
public sealed class AuthService(
    UserStore users,
    OrganisationStore organisations,
    PasswordHashing hashing,
    IOptions<AuthSettings> settings,
    TimeProvider time)
{
    private AuthSettings Settings => settings.Value;

    /// <summary>Signs a user in (FSD §6.1).</summary>
    /// <exception cref="InvalidCredentialsException">Wrong email or password, or the user was removed.
    /// The same error is used whether or not the email exists (FSD §4.6).</exception>
    /// <exception cref="AccountLockedException">Too many failed attempts in a row.</exception>
    /// <exception cref="TemporaryPasswordExpiredException">The temporary password is older than 72 hours.</exception>
    public async Task<SignedInUser> SignInAsync(String? email, String? password, CancellationToken cancellationToken = default)
    {
        String normalisedEmail = EmailAddress.Normalise(email);
        String suppliedPassword = password ?? String.Empty;
        DateTime now = time.GetUtcNow().UtcDateTime;

        UserDocument? user = normalisedEmail.Length == 0
            ? null
            : await users.FindByEmailAsync(normalisedEmail, cancellationToken);

        if (user is null || user.State == UserState.Removed)
        {
            hashing.VerifyDecoy(suppliedPassword);
            throw new InvalidCredentialsException();
        }

        if (user.LockedUntil is { } lockedUntil)
        {
            if (lockedUntil > now)
            {
                throw new AccountLockedException();
            }

            // The lock has expired: start counting failures again.
            await users.ResetFailedSignInsAsync(user.Id, now, cancellationToken);
            user.FailedSignInCount = 0;
            user.LockedUntil = null;
        }

        (Boolean matches, Boolean needsRehash) = hashing.Verify(user.PasswordHash, suppliedPassword);
        if (!matches)
        {
            await users.RecordFailedSignInAsync(
                user.Id,
                Settings.LockoutThreshold,
                lockUntil: now.AddMinutes(Settings.LockoutMinutes),
                now,
                cancellationToken);
            throw new InvalidCredentialsException();
        }

        if (user.MustChangePassword && user.TemporaryPasswordExpiresAt is { } expiresAt && expiresAt <= now)
        {
            throw new TemporaryPasswordExpiredException();
        }

        if (user.FailedSignInCount > 0)
        {
            await users.ResetFailedSignInsAsync(user.Id, now, cancellationToken);
        }

        if (needsRehash)
        {
            await users.UpdatePasswordHashAsync(user.Id, hashing.Hash(suppliedPassword), cancellationToken);
        }

        OrganisationDocument organisation = await organisations.GetAsync(user.OrganisationId, cancellationToken)
                                            ?? throw new InvalidCredentialsException();

        return new SignedInUser(
            user.Id,
            organisation.Id,
            organisation.Name,
            user.Name,
            user.Email,
            user.Role,
            user.MustChangePassword,
            user.SecurityStamp);
    }

    /// <summary>
    /// The user's current state for the per-request session check, or <c>null</c> if they no longer
    /// exist or were removed (TSD §5.2).
    /// </summary>
    public async Task<SessionState?> GetSessionStateAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        UserDocument? user = await users.GetForSessionAsync(userId, cancellationToken);

        return user is null || user.State == UserState.Removed
            ? null
            : new SessionState(user.Id, user.OrganisationId, user.Name, user.Email, user.Role, user.MustChangePassword, user.SecurityStamp);
    }

    /// <summary>The signed-in user and their organisation, for <c>GET /auth/me</c>.</summary>
    public async Task<(SessionState User, OrganisationDocument Organisation)> GetSessionAsync(
        Guid userId, CancellationToken cancellationToken = default)
    {
        SessionState user = await GetSessionStateAsync(userId, cancellationToken) ?? throw new UnauthenticatedException();
        OrganisationDocument organisation = await organisations.GetAsync(user.OrganisationId, cancellationToken)
                                            ?? throw new UnauthenticatedException();
        return (user, organisation);
    }

    /// <summary>
    /// Changes the signed-in user's own password (FSD §6.5, S-02, S-09) and returns the new security stamp.
    /// The current password may be left out only while a temporary password must be replaced: the user
    /// proved it by signing in moments ago.
    /// </summary>
    public async Task<String> ChangePasswordAsync(
        Guid userId, String? currentPassword, String? newPassword, CancellationToken cancellationToken = default)
    {
        UserDocument user = await users.GetForSessionAsync(userId, cancellationToken) is { State: UserState.Active } found
            ? found
            : throw new UnauthenticatedException();

        if (String.IsNullOrEmpty(currentPassword))
        {
            if (!user.MustChangePassword)
            {
                throw FieldValidation.Field("currentPassword", FieldRules.Required, "Enter your current password.");
            }
        }
        else if (!hashing.Verify(user.PasswordHash, currentPassword).Matches)
        {
            throw FieldValidation.Field("currentPassword", FieldRules.CurrentPasswordIncorrect, "Your current password is incorrect.");
        }

        PasswordRules.Validate(newPassword, user.Email);

        if (hashing.Verify(user.PasswordHash, newPassword!).Matches)
        {
            throw FieldValidation.Field("newPassword", FieldRules.PasswordUnchanged,
                "Your new password must be different from your current password.");
        }

        String stamp = SecurityStamp.New();
        await users.SetPasswordAsync(
            user.Id,
            hashing.Hash(newPassword!),
            stamp,
            mustChangePassword: false,
            temporaryPasswordExpiresAt: null,
            time.GetUtcNow().UtcDateTime,
            cancellationToken);

        return stamp;
    }
}
