namespace Tcms.Repository.Cases;

/// <summary>What a stored value is on the wire.</summary>
internal static class Wire
{
    /// <summary>A <c>timestamptz</c> read back as an unspecified-kind <see cref="DateTime"/> is a UTC instant.</summary>
    public static DateTimeOffset Instant(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    public static DateTimeOffset? Instant(DateTime? value) => value is { } present ? Instant(present) : null;
}
