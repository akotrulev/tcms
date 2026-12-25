namespace Tcms.Tracker.Releases.Changes;

/// <summary>Working days are Monday to Friday, in UTC: there is no company calendar (plan 051 spec). Pure.</summary>
internal static class WorkingDays
{
    /// <summary>00:00 UTC of the last working day before the day <paramref name="now"/> falls on in UTC.</summary>
    public static DateTimeOffset StartOfPrevious(DateTimeOffset now)
    {
        var today = now.UtcDateTime.Date;
        var back = today.DayOfWeek switch
        {
            DayOfWeek.Monday => 3,
            DayOfWeek.Sunday => 2,
            _ => 1,
        };
        return new DateTimeOffset(DateTime.SpecifyKind(today.AddDays(-back), DateTimeKind.Utc));
    }
}
