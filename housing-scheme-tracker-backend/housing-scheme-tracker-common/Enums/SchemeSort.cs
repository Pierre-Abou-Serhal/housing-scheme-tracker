namespace Common.Enums;

/// <summary>How the pipeline can be sorted (FSD §5.4, §10.5). Ties are broken by name, A to Z.</summary>
public enum SchemeSort
{
    Name,
    Status,
    TotalHomes,
    AffordablePercentHomes,
    TotalGdv,
    UpdatedAt,
}

public static class SchemeSortExtensions
{
    /// <summary>The API value, for example <c>totalHomes</c>.</summary>
    public static String Code(this SchemeSort sort) =>
        System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(sort.ToString());

    /// <summary>Reads an API value such as <c>totalHomes</c> (ignoring case).</summary>
    public static Boolean TryParseCode(String? code, out SchemeSort sort)
    {
        foreach (SchemeSort candidate in Enum.GetValues<SchemeSort>())
        {
            if (String.Equals(candidate.Code(), code?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                sort = candidate;
                return true;
            }
        }

        sort = default;
        return false;
    }
}
