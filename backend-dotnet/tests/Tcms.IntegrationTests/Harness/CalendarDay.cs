namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A contract <c>date</c> (plan 032 Q1). The generated records type it <see cref="DateTimeOffset"/>: a request writes the value's own
/// day, and a response reads it at local midnight, so only the day of either is ever compared.
/// </summary>
public static class CalendarDay
{
    public static DateTimeOffset Of(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    public static DateOnly On(DateTimeOffset value) => DateOnly.FromDateTime(value.Date);

    public static DateOnly? On(DateTimeOffset? value) => value is { } present ? On(present) : null;

    /// <summary>The day as a query string and a problem's <c>detail</c> write it.</summary>
    public static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
