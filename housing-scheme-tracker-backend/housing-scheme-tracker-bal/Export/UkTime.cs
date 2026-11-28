namespace housing_scheme_tracker_bal.Export;

/// <summary>
/// UK local time (FSD §1.3), worked out from the British Summer Time rule rather than the operating
/// system's time zone data, which the chiseled runtime image does not include. BST (UTC+1) runs from
/// 01:00 UTC on the last Sunday of March to 01:00 UTC on the last Sunday of October; otherwise UK time is UTC.
/// </summary>
public static class UkTime
{
    public static DateTime FromUtc(DateTime utc)
    {
        utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        DateTime summerStarts = LastSundayOf(utc.Year, 3).AddHours(1);
        DateTime summerEnds = LastSundayOf(utc.Year, 10).AddHours(1);
        Boolean summer = utc >= summerStarts && utc < summerEnds;
        return DateTime.SpecifyKind(summer ? utc.AddHours(1) : utc, DateTimeKind.Unspecified);
    }

    private static DateTime LastSundayOf(Int32 year, Int32 month)
    {
        DateTime last = new(year, month, DateTime.DaysInMonth(year, month), 0, 0, 0, DateTimeKind.Utc);
        return last.AddDays(-(Int32)last.DayOfWeek);
    }
}
