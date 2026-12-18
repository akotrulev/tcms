using System.Text.RegularExpressions;

namespace Tcms.Execution.Ingestion;

/// <summary>The pure half of the matching ladder — the Java <c>AutomationMatcher</c>'s helpers.</summary>
internal static partial class MatchLadder
{
    public static IReadOnlyList<CaseMatch> Unmatched(IReadOnlyList<IngestedResult> results) =>
        [.. results.Select(result => new CaseMatch(result, MatchKinds.Unmatched, null))];

    /// <summary>Every distinct name among the results still unmatched.</summary>
    public static IReadOnlyList<string> NamesStillOpen(IReadOnlyList<CaseMatch> matches, Func<IngestedResult, string> naming) =>
    [
        .. matches.Where(match => match.CaseId is null)
            .Select(match => naming(match.Result))
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.Ordinal),
    ];

    /// <summary>Fills each still-unmatched entry the rung can answer; an earlier rung's answer stands. Order is kept.</summary>
    public static IReadOnlyList<CaseMatch> Resolve(
        IReadOnlyList<CaseMatch> matches, string kind, Func<IngestedResult, Guid?> lookup) =>
    [
        .. matches.Select(match => match.CaseId is null && lookup(match.Result) is { } caseId
            ? match with { Kind = kind, CaseId = caseId }
            : match),
    ];

    /// <summary>Every display-key-shaped token in <paramref name="name"/>, once each, in order.</summary>
    public static IReadOnlyList<string> DisplayKeysIn(string name) =>
        [.. DisplayKey().Matches(name).Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal)];

    /// <summary>The one case the name's keys resolve to, or null when they name none, or several.</summary>
    public static Guid? SoleCase(string name, IReadOnlyDictionary<string, Guid> byDisplayKey)
    {
        var found = DisplayKeysIn(name)
            .Where(byDisplayKey.ContainsKey)
            .Select(token => byDisplayKey[token])
            .Distinct()
            .ToList();
        return found.Count == 1 ? found[0] : null;
    }

    // ECMAScript keeps \b to ASCII word characters, as the Java's is. The prefix is a project's short code, so it is capped.
    [GeneratedRegex(@"\b([A-Z][A-Z0-9]{0,9}-[0-9]+)\b", RegexOptions.ECMAScript)]
    private static partial Regex DisplayKey();
}
