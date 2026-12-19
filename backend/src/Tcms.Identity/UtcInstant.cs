namespace Tcms.Identity;

/// <summary>A <c>timestamptz</c> column, read as a UTC <see cref="DateTime"/>, put on the wire as an instant.</summary>
internal static class UtcInstant
{
    public static DateTimeOffset Of(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    public static DateTimeOffset? Of(DateTime? value) => value is { } present ? Of(present) : null;
}
