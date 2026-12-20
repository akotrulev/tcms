using Cronos;

namespace Tcms.Execution.Schedules;

/// <summary>
/// The one place a cron expression and a zone become a time — the Java <c>CronSchedule</c>, over Cronos (plan 028 D3). The write
/// path validates through it and the poller computes through it, so the two cannot read one expression differently. The arithmetic
/// is wall-clock in the schedule's zone; where Cronos reads differently from Spring's <c>CronExpression</c> is plan 028 D33.
/// </summary>
internal sealed class CronSchedule
{
    /// <summary>The longest expression accepted, the contract's <c>maxLength</c>; checked before the parse.</summary>
    public const int MaxExpression = 100;

    private const int Fields = 6;
    private const int DayOfWeekField = 5;

    private readonly CronExpression expression;
    private readonly TimeZoneInfo zone;

    private CronSchedule(CronExpression expression, TimeZoneInfo zone)
    {
        this.expression = expression;
        this.zone = zone;
    }

    /// <summary>Null when either half cannot be read: a <c>400</c> on write, never a stored row.</summary>
    public static CronSchedule? Parse(string? expression, string? zoneId) =>
        ZoneOf(zoneId) is { } zone && ExpressionOf(expression) is { } cron ? new CronSchedule(cron, zone) : null;

    /// <summary>
    /// The IANA zone of exactly this id, else null. A Windows id is refused, and so is another casing, which would be found only
    /// where the file system ignores case.
    /// </summary>
    public static TimeZoneInfo? ZoneOf(string? zoneId)
    {
        var id = zoneId?.Trim();
        return !string.IsNullOrEmpty(id)
            && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)
            && zone.HasIanaId
            && string.Equals(zone.Id, id, StringComparison.Ordinal)
                ? zone
                : null;
    }

    public static bool IsZone(string? zoneId) => ZoneOf(zoneId) is not null;

    public static bool IsExpression(string? expression) => ExpressionOf(expression) is not null;

    /// <summary>
    /// When a schedule is next due, counted from <paramref name="from"/> and never from a missed slot. Null is a real answer: the
    /// expression has nothing left, or the stored cadence cannot be read, and the schedule will not fire again.
    /// </summary>
    public static DateTimeOffset? NextFireOf(string expression, string zoneId, DateTimeOffset from) =>
        Parse(expression, zoneId)?.NextAfter(from);

    /// <summary>The first occurrence strictly after <paramref name="moment"/>, in UTC, or null when there is none.</summary>
    public DateTimeOffset? NextAfter(DateTimeOffset moment) =>
        expression.GetNextOccurrence(moment, zone)?.ToUniversalTime();

    private static CronExpression? ExpressionOf(string? expression)
    {
        var text = expression?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxExpression || text.Contains('\0', StringComparison.Ordinal))
        {
            return null;
        }

        return CronExpression.TryParse(SpringDaysOfWeek(text), CronFormat.IncludeSeconds, out var parsed) ? parsed : null;
    }

    /// <summary>
    /// A stepped <c>*</c> in day-of-week counts from Monday (1–7), as Spring counts it; Cronos counts from Sunday (0–6), so
    /// <c>*&#47;2</c> would silently name other days.
    /// </summary>
    private static string SpringDaysOfWeek(string expression)
    {
        var fields = expression.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length != Fields || !fields[DayOfWeekField].StartsWith("*/", StringComparison.Ordinal))
        {
            return expression;
        }

        fields[DayOfWeekField] = string.Concat("1-7", fields[DayOfWeekField].AsSpan(1));
        return string.Join(' ', fields);
    }
}
