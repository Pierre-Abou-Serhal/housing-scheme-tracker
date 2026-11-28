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
