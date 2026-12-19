namespace Tcms.Time;

/// <summary>Stored values as the generated contract types spell them.</summary>
internal static class TimeWire
{
    /// <summary>A <c>timestamptz</c>, which Npgsql reads as UTC.</summary>
    public static DateTimeOffset Instant(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    public static DateTimeOffset? Instant(DateTime? value) => value is { } present ? Instant(present) : null;

    /// <summary>A contract <c>date</c>, of which the generated converter writes the day alone.</summary>
    public static DateTimeOffset Day(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
}
