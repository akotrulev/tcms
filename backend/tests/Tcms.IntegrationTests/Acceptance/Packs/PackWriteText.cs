using System.Text.RegularExpressions;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>Reads a prompt whose wording and layout are not specified (test cases 044, "Prompt assertions").</summary>
public static partial class PackWriteText
{
    /// <summary>
    /// Whether <paramref name="key"/> stands on a line that says <paramref name="phrase"/>, or under a heading that does: the nearest line
    /// above it that is not blank, not indented, not a list item or table row, and names no issue.
    /// </summary>
    public static bool Listed(string prompt, string key, string phrase)
    {
        var lines = prompt.ReplaceLineEndings("\n").Split('\n');
        var named = new Regex($@"\b{Regex.Escape(key)}\b", RegexOptions.CultureInvariant);
        return Enumerable.Range(0, lines.Length)
            .Where(index => named.IsMatch(lines[index]))
            .Any(index => Says(lines[index], phrase) || Says(HeadingAbove(lines, index), phrase));
    }

    private static string HeadingAbove(string[] lines, int index) =>
        lines.Take(index).LastOrDefault(line => line.Length > 0 && !ItemOrContinuation().IsMatch(line) && !IssueKey().IsMatch(line))
        ?? string.Empty;

    private static bool Says(string line, string phrase) => line.Contains(phrase, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"^(\s|[-*+]\s|\d+[.)]\s|\|)")]
    private static partial Regex ItemOrContinuation();

    [GeneratedRegex(@"\b[A-Z][A-Z0-9]*-\d+\b")]
    private static partial Regex IssueKey();
}
