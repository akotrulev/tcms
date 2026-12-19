namespace Tcms.Staffing;

/// <summary>
/// The range a capacity question is asked over — the Java <c>StaffingWindow</c>. Unsent bounds are the first of this month and three
/// months on, and no window is longer than a year and a day, since the arithmetic walks it day by day.
/// </summary>
internal sealed record StaffingWindow(DateOnly From, DateOnly To)
{
    private const int MaxDays = 366;
    private const int DefaultMonths = 3;

    public static StaffingWindow Of(DateOnly? from, DateOnly? to, DateOnly today)
    {
        var start = from ?? new DateOnly(today.Year, today.Month, 1);
        var end = to ?? (start <= DateOnly.MaxValue.AddMonths(-DefaultMonths) ? start.AddMonths(DefaultMonths) : DateOnly.MaxValue);
        var ceiling = DateOnly.FromDayNumber(Math.Min(start.DayNumber + MaxDays, DateOnly.MaxValue.DayNumber));
        return new StaffingWindow(start, end > ceiling ? ceiling : end);
    }
}
