namespace Tcms.Execution.Ingestion;

internal static class ReportText
{
    private static readonly char[] ControlsAndSpace = [.. Enumerable.Range(0, ' ' + 1).Select(code => (char)code)];

    /// <summary>The Java <c>String.trim</c>: controls and space only, so a non-breaking space stays part of a name.</summary>
    public static string Trim(string value) => value.Trim(ControlsAndSpace);

    /// <summary>Trimmed, or null when nothing is left.</summary>
    public static string? TrimToNull(string? value) =>
        value is null || Trim(value) is not { Length: > 0 } trimmed ? null : trimmed;
}
