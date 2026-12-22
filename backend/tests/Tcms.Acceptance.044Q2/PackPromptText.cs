using System.Text.RegularExpressions;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// Reads a prompt whose wording and layout are not specified. A literal is found wherever the text wraps, ignoring case, and
/// <c>must-test</c> and <c>evidence-only</c> read as the same words unhyphenated, as the spec writes both; an issue key is matched whole,
/// so <c>STK-1</c> is not found inside <c>STK-10</c>.
/// </summary>
public static partial class PackPromptText
{
    /// <summary>The literals the prompt does not hold.</summary>
    public static IReadOnlyList<string> Missing(string prompt, IEnumerable<string> literals)
    {
        var flat = Flat(prompt);
        return literals.Where(literal => !flat.Contains(Flat(literal), StringComparison.OrdinalIgnoreCase)).ToList();
    }

    /// <summary>The literals the prompt does hold.</summary>
    public static IReadOnlyList<string> Found(string prompt, IEnumerable<string> literals)
    {
        var flat = Flat(prompt);
        return literals.Where(literal => flat.Contains(Flat(literal), StringComparison.OrdinalIgnoreCase)).ToList();
    }

    /// <summary>The issue keys the prompt names anywhere.</summary>
    public static IReadOnlyList<string> Named(string prompt, params string[] keys) =>
        keys.Where(key => Whole(key).IsMatch(prompt)).ToList();

    /// <summary>A pattern that matches <paramref name="literals"/> in that order in a flattened prompt.</summary>
    public static string InOrder(IEnumerable<string> literals) =>
        "(?i)" + string.Join(".*", literals.Select(literal => Regex.Escape(Flat(literal))));

    /// <summary>The prompt on one line, every run of white space one space.</summary>
    public static string Flat(string text) => Unhyphenated(WhiteSpace().Replace(text, " ").Trim());

    /// <summary>
    /// Whether <paramref name="key"/> stands on a line that says <paramref name="phrase"/>, or under a heading that does: the nearest line
    /// above it that is not blank, not indented, not a list item or table row, and names no issue.
    /// </summary>
    public static bool Listed(string prompt, string key, string phrase)
    {
        var lines = prompt.ReplaceLineEndings("\n").Split('\n');
        var named = Whole(key);
        return Enumerable.Range(0, lines.Length)
            .Where(index => named.IsMatch(lines[index]))
            .Any(index => Says(lines[index], phrase) || Says(HeadingAbove(lines, index), phrase));
    }

    private static string HeadingAbove(string[] lines, int index) =>
        lines.Take(index).LastOrDefault(line => line.Length > 0 && !ItemOrContinuation().IsMatch(line) && !IssueKey().IsMatch(line))
        ?? string.Empty;

    private static bool Says(string line, string phrase) => Unhyphenated(line).Contains(phrase, StringComparison.OrdinalIgnoreCase);

    private static string Unhyphenated(string text) => HyphenatedMark().Replace(text, " ");

    private static Regex Whole(string key) => new($@"\b{Regex.Escape(key)}\b", RegexOptions.CultureInvariant);

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();

    [GeneratedRegex(@"^(\s|[-*+]\s|\d+[.)]\s|\|)")]
    private static partial Regex ItemOrContinuation();

    [GeneratedRegex(@"\b[A-Z][A-Z0-9]*-\d+\b")]
    private static partial Regex IssueKey();

    [GeneratedRegex(@"(?<=\bmust)-(?=test\b)|(?<=\bevidence)-(?=only\b)", RegexOptions.IgnoreCase)]
    private static partial Regex HyphenatedMark();
}
