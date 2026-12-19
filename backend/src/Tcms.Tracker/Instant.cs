namespace Tcms.Tracker;

/// <summary>A column's value as the wire writes it: a <c>timestamptz</c> in UTC, a <c>date</c> as the day it names.</summary>
internal static class Instant
{
    public static DateTimeOffset Of(DateTime stored) => new(DateTime.SpecifyKind(stored, DateTimeKind.Utc));

    public static DateTimeOffset? Of(DateTime? stored) => stored is { } value ? Of(value) : null;

    public static DateTimeOffset? Day(DateOnly? day) =>
        day is { } value ? new DateTimeOffset(value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : null;
}
