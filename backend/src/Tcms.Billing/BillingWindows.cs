namespace Tcms.Billing;

/// <summary>
/// The calendar windows the summaries count in, all in UTC: <c>issued_at</c> is an instant and a company has no time zone, which is
/// also what an invoice number's year is read in.
/// </summary>
internal static class BillingWindows
{
    /// <summary>The month an invoice is billed by, which is not a timesheet's fortnight.</summary>
    public static (DateOnly First, DateOnly Last) MonthOf(DateOnly day) =>
        (new(day.Year, day.Month, 1), new(day.Year, day.Month, DateTime.DaysInMonth(day.Year, day.Month)));

    /// <summary>
    /// The calendar year of <paramref name="day"/> as the half-open range of instants <c>[From, To)</c>. The year after the last
    /// representable one does not exist, so that year ends at <see cref="DateTime.MaxValue"/>, which Npgsql sends as infinity.
    /// </summary>
    public static (DateTime From, DateTime To) YearOf(DateOnly day)
    {
        var from = new DateTime(day.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var to = day.Year == DateTime.MaxValue.Year ? DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc) : from.AddYears(1);
        return (from, to);
    }

    /// <summary>Whether <paramref name="worked"/> is in the calendar quarter of <paramref name="today"/>, up to its month.</summary>
    public static bool InQuarterToDate(DateOnly worked, DateOnly today)
    {
        var quarterStart = new DateOnly(today.Year, ((today.Month - 1) / 3 * 3) + 1, 1);
        return worked >= quarterStart && worked <= MonthOf(today).Last;
    }
}
