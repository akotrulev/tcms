namespace Tcms.Tracker.Imports;

/// <summary>How a source's names are matched: trimmed, without regard to case.</summary>
internal static class ImportNames
{
    public static StringComparer Comparer => StringComparer.OrdinalIgnoreCase;

    public static string Key(string? name) => name?.Trim() ?? string.Empty;
}
