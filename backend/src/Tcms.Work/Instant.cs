namespace Tcms.Work;

/// <summary>A <c>date</c> column as the wire writes it: the day it names.</summary>
internal static class Instant
{
    public static DateTimeOffset? Day(DateOnly? day) =>
        day is { } value ? new DateTimeOffset(value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : null;
}
