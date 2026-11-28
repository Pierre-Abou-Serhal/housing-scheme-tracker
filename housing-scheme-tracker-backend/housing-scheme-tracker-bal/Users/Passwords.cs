using System.Security.Cryptography;
using Common.Constants;
using Common.Contracts.Errors;
using Common.Exceptions;
using Microsoft.AspNetCore.Identity;

namespace housing_scheme_tracker_bal.Users;

/// <summary>Password rules (FSD §4.6).</summary>
public static class PasswordRules
{
    /// <summary>
    /// Checks a new password: 12 to 128 characters, any characters allowed, and not the same as the
    /// user's email address. Whether it differs from the current password is checked by the caller.
    /// </summary>
    /// <exception cref="ValidationFailedException">The password breaks a rule.</exception>
    public static void Validate(String? password, String email, String field = "newPassword")
    {
        String value = password ?? String.Empty;

        if (value.Length is < UserLimits.PasswordMinLength or > UserLimits.PasswordMaxLength)
        {
            throw new ValidationFailedException(
            [
                new FieldError(field, FieldRules.PasswordLength,
                    $"Your password must be between {UserLimits.PasswordMinLength} and {UserLimits.PasswordMaxLength} characters."),
            ]);
        }

        if (String.Equals(value.Trim(), email, StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationFailedException(
            [
                new FieldError(field, FieldRules.PasswordSameAsEmail, "Your password must not be your email address."),
            ]);
        }
    }
}

/// <summary>
/// Temporary passwords (FSD §4.6): 16 characters from letters and digits, leaving out characters that
/// are easily confused (O, 0, I, l, 1).
/// </summary>
public static class TemporaryPassword
{
    public const String Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

    public static String Generate() =>
        new(RandomNumberGenerator.GetItems<Char>(Alphabet, UserLimits.TemporaryPasswordLength));
}

/// <summary>
/// Password hashing with ASP.NET Core Identity's hasher (PBKDF2, HMAC-SHA512, random salt), used on its
/// own (TSD §5.1, T-5).
/// </summary>
public sealed class PasswordHashing
{
    private static readonly Object NoUser = new();
    private readonly PasswordHasher<Object> hasher = new();

    /// <summary>A hash of an unguessable value, verified when no user matches, so a sign-in takes the
    /// same time whether or not the email exists.</summary>
    private readonly String decoyHash;

    public PasswordHashing()
    {
        decoyHash = hasher.HashPassword(NoUser, TemporaryPassword.Generate());
    }

    public String Hash(String password) => hasher.HashPassword(NoUser, password);

    /// <summary>Whether <paramref name="password"/> matches, and whether the hash should be upgraded.</summary>
    public (Boolean Matches, Boolean NeedsRehash) Verify(String hash, String password)
    {
        PasswordVerificationResult result = hasher.VerifyHashedPassword(NoUser, hash, password);
        return (result != PasswordVerificationResult.Failed, result == PasswordVerificationResult.SuccessRehashNeeded);
    }

    public void VerifyDecoy(String password) => hasher.VerifyHashedPassword(NoUser, decoyHash, password);
}

/// <summary>Security stamps (TSD §5.2): a new random value ends every session holding the old one.</summary>
public static class SecurityStamp
{
    public static String New() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
}

/// <summary>Email addresses (FSD §3.3): trimmed, lower case, at most 254 characters.</summary>
public static class EmailAddress
{
    public static String Normalise(String? email) => (email ?? String.Empty).Trim().ToLowerInvariant();

    public static Boolean IsValid(String normalised)
    {
        if (normalised.Length is 0 or > UserLimits.EmailMaxLength || normalised.Any(Char.IsWhiteSpace))
        {
            return false;
        }

        Int32 at = normalised.IndexOf('@', StringComparison.Ordinal);
        Int32 lastDot = normalised.LastIndexOf('.');

        return at > 0
               && at == normalised.LastIndexOf('@')
               && lastDot > at + 1
               && lastDot < normalised.Length - 1;
    }
}
