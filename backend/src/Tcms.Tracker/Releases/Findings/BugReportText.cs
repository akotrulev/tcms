using System.Globalization;
using Tcms.Tracker.Persistence;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>
/// A finding's report as Markdown (plan 046): the description of the bug it becomes and the text of the comment on an issue
/// that already describes it. A section with nothing in it is left out. Pure.
/// </summary>
internal static class BugReportText
{
    /// <param name="foundInKey">The key of the issue whose test found it, or null.</param>
    /// <param name="stackName">The stack of the release, not the one the fix lies on.</param>
    /// <param name="files">Its own files and its cited result's, in the order shown; an image is shown in the text.</param>
    public static string Of(
        ReleaseFinding finding,
        string? foundInKey,
        string stackName,
        string version,
        IReadOnlyList<(Guid Id, string Filename, string ContentType)> files)
    {
        var expected = Present(
            finding.Expected, string.IsNullOrWhiteSpace(finding.DecidedBy) ? null : $"Source: {finding.DecidedBy}");
        var environment = Present(
            finding.Environment,
            string.IsNullOrWhiteSpace(finding.Build) ? null : $"build {finding.Build}",
            string.IsNullOrWhiteSpace(finding.Account) ? null : $"account: {finding.Account}");
        var evidence = files.Count > 0
            ? string.Join('\n', files.Select(Link))
            : string.IsNullOrWhiteSpace(finding.NoFileReason) ? null : $"No file: {finding.NoFileReason}";
        var about = foundInKey is null ? string.Empty : $"{foundInKey} in ";
        var last = string.Create(
            CultureInfo.InvariantCulture,
            $"Found while testing {about}{stackName} {version} (finding {finding.Number}).");
        return string.Join(
            "\n\n",
            Present(
                Section("Steps to reproduce", finding.Steps),
                Section("Expected result", string.Join("\n\n", expected)),
                Section("Actual result", finding.Actual),
                Section("Environment", string.Join(" · ", environment)),
                Section("Evidence", evidence),
                last));
    }

    private static IEnumerable<string> Present(params string?[] parts) =>
        parts.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part ?? string.Empty);

    private static string? Section(string heading, string? body) =>
        string.IsNullOrWhiteSpace(body) ? null : $"## {heading}\n{body}";

    private static string Link((Guid Id, string Filename, string ContentType) file)
    {
        var name = file.Filename
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("[", "\\[", StringComparison.Ordinal)
            .Replace("]", "\\]", StringComparison.Ordinal);
        var shown = file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ? "!" : string.Empty;
        return $"{shown}[{name}](attachment:{file.Id:D})";
    }
}
