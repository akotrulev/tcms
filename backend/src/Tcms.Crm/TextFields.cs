namespace Tcms.Crm;

internal static class TextFields
{
    /// <summary>
    /// The value trimmed, or null when nothing is left: an empty string is a field the user cleared, not a second way to say
    /// "not recorded" (the Java <c>blankToNull</c>).
    /// </summary>
    public static string? BlankToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
