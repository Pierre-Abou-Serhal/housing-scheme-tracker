namespace Common.Enums;

/// <summary>Scheme lifecycle status (FSD §3.6). Sent and stored as <c>APPRAISAL</c>, <c>ON_SITE</c>, …</summary>
public enum SchemeStatus
{
    Appraisal,
    Planning,
    OnSite,
    OnHold,
    Complete,
    Dropped,
}

public static class SchemeStatusExtensions
{
    /// <summary>All statuses in lifecycle order (FSD §3.6), used for sorting and status breakdowns.</summary>
    public static IReadOnlyList<SchemeStatus> All { get; } =
    [
        SchemeStatus.Appraisal,
        SchemeStatus.Planning,
        SchemeStatus.OnSite,
        SchemeStatus.OnHold,
        SchemeStatus.Complete,
        SchemeStatus.Dropped,
    ];

    /// <summary>The statuses shown by default in the pipeline and on the dashboard (FSD §3.6, BRD FR-4.5).</summary>
    public static IReadOnlyList<SchemeStatus> Active { get; } =
        [SchemeStatus.Appraisal, SchemeStatus.Planning, SchemeStatus.OnSite, SchemeStatus.OnHold];

    public static Boolean IsActive(this SchemeStatus status) => status is not (SchemeStatus.Complete or SchemeStatus.Dropped);

    public static Boolean IsFinal(this SchemeStatus status) => status is SchemeStatus.Complete or SchemeStatus.Dropped;

    /// <summary>Position in the lifecycle, 1 to 6 (FSD §3.6).</summary>
    public static Int32 LifecycleOrder(this SchemeStatus status) => (Int32)status + 1;

    /// <summary>The API code, for example <c>ON_SITE</c>.</summary>
    public static String Code(this SchemeStatus status) =>
        System.Text.Json.JsonNamingPolicy.SnakeCaseUpper.ConvertName(status.ToString());

    /// <summary>Reads an API code such as <c>ON_SITE</c> (ignoring case).</summary>
    public static Boolean TryParseCode(String? code, out SchemeStatus status)
    {
        foreach (SchemeStatus candidate in All)
        {
            if (String.Equals(candidate.Code(), code?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                status = candidate;
                return true;
            }
        }

        status = default;
        return false;
    }

    public static String Label(this SchemeStatus status) => status switch
    {
        SchemeStatus.Appraisal => "Appraisal",
        SchemeStatus.Planning => "Planning",
        SchemeStatus.OnSite => "On site",
        SchemeStatus.OnHold => "On hold",
        SchemeStatus.Complete => "Complete",
        SchemeStatus.Dropped => "Dropped",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };
}
