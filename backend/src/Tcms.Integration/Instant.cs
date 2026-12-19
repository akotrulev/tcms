namespace Tcms.Integration;

/// <summary>A <c>timestamptz</c> as the wire writes it: the column reads back as a UTC <see cref="DateTime"/>.</summary>
internal static class Instant
{
    public static DateTimeOffset Of(DateTime stored) => new(DateTime.SpecifyKind(stored, DateTimeKind.Utc));

    public static DateTimeOffset? Of(DateTime? stored) => stored is { } value ? Of(value) : null;
}
