namespace Tcms.Execution;

/// <summary>A <c>timestamptz</c> column as the instant the wire serves.</summary>
internal static class Instant
{
    public static DateTimeOffset? Of(DateTime? value) =>
        value is { } present ? new DateTimeOffset(DateTime.SpecifyKind(present, DateTimeKind.Utc)) : null;
}
