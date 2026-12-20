namespace Tcms.Time;

/// <summary>
/// The half-month cadence (016 D-a): the 1st to the 15th and the 16th to the month's last day. Derived, not configured, so two
/// clients cannot disagree about where a period starts.
/// </summary>
internal static class Periods
{
    public static PeriodBounds Containing(DateOnly date) =>
        date.Day <= 15
            ? new PeriodBounds(new DateOnly(date.Year, date.Month, 1), new DateOnly(date.Year, date.Month, 15))
            : new PeriodBounds(
                new DateOnly(date.Year, date.Month, 16),
                new DateOnly(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month)));
}
