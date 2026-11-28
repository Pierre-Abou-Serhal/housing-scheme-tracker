namespace Common.Constants;

/// <summary>
/// Scheme validation rule IDs, returned in <c>error.fields[].rule</c> (FSD §4.1, §10.2).
/// </summary>
public static class ValidationRules
{
    public const String NameRequired = "V-01";
    public const String NameTooLong = "V-02";
    public const String NameNotUnique = "V-03";
    public const String AddressLine1Required = "V-04";
    public const String AddressLineTooLong = "V-05";
    public const String TownTooLong = "V-06";
    public const String PostcodeRequired = "V-07";
    public const String PostcodeInvalid = "V-08";
    public const String HomesOutOfRange = "V-09";
    public const String AverageValueOutOfRange = "V-10";
    public const String AverageValueRequired = "V-11";
}

/// <summary>
/// Rule IDs for fields outside the scheme form (users, passwords, organisations), which the FSD lists
/// without numbers.
/// </summary>
public static class FieldRules
{
    public const String Required = "REQUIRED";
    public const String MaxLength = "MAX_LENGTH";
    public const String Email = "EMAIL";
    public const String PasswordLength = "PASSWORD_LENGTH";
    public const String PasswordSameAsEmail = "PASSWORD_SAME_AS_EMAIL";
    public const String PasswordUnchanged = "PASSWORD_UNCHANGED";
    public const String CurrentPasswordIncorrect = "CURRENT_PASSWORD_INCORRECT";
}

/// <summary>User and organisation field limits (FSD §3.2, §3.3, §4.6).</summary>
public static class UserLimits
{
    public const Int32 NameMaxLength = 100;
    public const Int32 EmailMaxLength = 254;
    public const Int32 OrganisationNameMaxLength = 150;
    public const Int32 PasswordMinLength = 12;
    public const Int32 PasswordMaxLength = 128;
    public const Int32 TemporaryPasswordLength = 16;
}
