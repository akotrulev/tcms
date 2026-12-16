using System.Text.RegularExpressions;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Scans the schema's comments for the identifiers they name: <c>table.column</c> references, and bare
/// snake_case tokens that are not part of one. The rules over the result live in <c>SchemaCommentTests</c>.
/// </summary>
public static partial class SchemaCommentScan
{
    /// <summary>
    /// Every <c>table.column</c> whose table is one of ours, by comment: those the table has, counted, and those
    /// it does not, listed. A prefix that names no table of ours (<c>plan §6f</c>, a Java call) is not a reference.
    /// </summary>
    public static QualifiedScan QualifiedReferences(
        IReadOnlyDictionary<string, string> comments, IReadOnlyDictionary<string, IReadOnlySet<string>> columnsByTable)
    {
        ArgumentNullException.ThrowIfNull(comments);
        ArgumentNullException.ThrowIfNull(columnsByTable);
        var resolved = 0;
        var unresolved = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var (label, text) in comments)
        {
            foreach (Match match in Qualified().Matches(text))
            {
                var table = match.Groups[1].Value;
                var column = match.Groups[2].Value;
                if (!columnsByTable.TryGetValue(table, out var columns))
                {
                    continue;
                }

                if (columns.Contains(column))
                {
                    resolved++;
                }
                else
                {
                    Add(unresolved, label, $"{table}.{column}");
                }
            }
        }

        return new QualifiedScan(resolved, Flatten(unresolved));
    }

    /// <summary>Every bare snake_case token, by comment — a token inside a <c>table.column</c> is the other rule's.</summary>
    public static IReadOnlyList<(string Comment, string Token)> BareTokens(IReadOnlyDictionary<string, string> comments)
    {
        ArgumentNullException.ThrowIfNull(comments);
        var tokens = new List<(string, string)>();
        foreach (var (label, text) in comments)
        {
            foreach (Match match in SnakeCase().Matches(text))
            {
                if (!IsPartOfAQualifiedName(text, match.Index, match.Index + match.Length))
                {
                    tokens.Add((label, match.Value));
                }
            }
        }

        return tokens;
    }

    private static bool IsPartOfAQualifiedName(string text, int start, int end)
    {
        var dotBefore = start > 0 && text[start - 1] == '.';
        var dotAfter = end + 1 < text.Length && text[end] == '.' && (char.IsLetterOrDigit(text[end + 1]) || text[end + 1] == '_');
        return dotBefore || dotAfter;
    }

    private static void Add(SortedDictionary<string, SortedSet<string>> found, string label, string value)
    {
        if (!found.TryGetValue(label, out var values))
        {
            values = new SortedSet<string>(StringComparer.Ordinal);
            found[label] = values;
        }

        values.Add(value);
    }

    private static IReadOnlyList<string> Flatten(SortedDictionary<string, SortedSet<string>> found) =>
        found.Select(pair => $"{pair.Key}: {string.Join(", ", pair.Value)}").ToList();

    [GeneratedRegex(@"\b([a-z][a-z0-9_]*)\.([a-z][a-z0-9_]*)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Qualified();

    [GeneratedRegex(@"\b[a-z][a-z0-9]*(?:_[a-z0-9]+)+\b", RegexOptions.CultureInvariant)]
    private static partial Regex SnakeCase();
}

/// <summary>How many <c>table.column</c> references resolved, and each comment's that did not.</summary>
public sealed record QualifiedScan(int Resolved, IReadOnlyList<string> Unresolved);
