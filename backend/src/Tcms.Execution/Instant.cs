namespace Tcms.Execution;

/// <summary>A <c>timestamptz</c> column as the instant the wire serves.</summary>
internal static class Instant
{
    public static DateTimeOffset Of(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    public static DateTimeOffset? Of(DateTime? value) => value is { } present ? Of(present) : null;
}
