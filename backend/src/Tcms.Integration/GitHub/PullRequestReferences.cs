using System.Text.RegularExpressions;

namespace Tcms.Integration.GitHub;

/// <summary>An issue of the connected project a pull request names, and whether it delivers it or only mentions it.</summary>
internal sealed record PullRequestReference(string IssueKey, bool Delivers);

/// <summary>
/// Which issue keys of one project a pull request names (plan 038 §2). A key is <c>KEY-n</c> in any case with no letter or digit
/// touching it. In the title or the head branch it delivers; in the description it delivers right after <c>close</c>,
/// <c>closes</c>, <c>closed</c>, <c>fix</c>, <c>fixes</c>, <c>fixed</c>, <c>resolve</c>, <c>resolves</c> or <c>resolved</c> (an optional
/// <c>:</c>) and otherwise only mentions. A title starting <c>Revert "</c> makes every reference a mention. A number has no leading
/// zero and at most nine digits, so <c>ACME-007</c> and a longer run name no issue.
/// </summary>
internal static class PullRequestReferences
{
    private const string Revert = "Revert \"";

    private const string Closing = "(?:closes|closed|close|fixes|fixed|fix|resolves|resolved|resolve)(?:[ \\t]*:[ \\t]*|[ \\t]+)";

    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(2);

    /// <returns>Each named issue once, in the order first seen (title, branch, then description); it delivers if any place delivers it.</returns>
    public static IReadOnlyList<PullRequestReference> Of(string projectKey, string title, string headBranch, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectKey);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(headBranch);
        var key = Regex.Escape(projectKey);
        var number = $"{key}-(?<n>[1-9][0-9]{{0,8}})(?![A-Za-z0-9])";
        var anywhere = Pattern($"(?<![A-Za-z0-9]){number}");
        var afterClosing = Pattern($"(?<![A-Za-z0-9]){Closing}{number}");
        var reverted = title.StartsWith(Revert, StringComparison.Ordinal);

        var found = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var text in new[] { title, headBranch })
        {
            Collect(found, projectKey, anywhere, text, delivers: !reverted);
        }

        if (description is not null)
        {
            Collect(found, projectKey, anywhere, description, delivers: false);
            if (!reverted)
            {
                Collect(found, projectKey, afterClosing, description, delivers: true);
            }
        }

        return [.. found.Select(entry => new PullRequestReference(entry.Key, entry.Value))];
    }

    private static Regex Pattern(string pattern) =>
        new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout);

    private static void Collect(Dictionary<string, bool> found, string projectKey, Regex pattern, string text, bool delivers)
    {
        foreach (Match match in pattern.Matches(text))
        {
            var issueKey = $"{projectKey}-{match.Groups["n"].Value}";
            found[issueKey] = found.GetValueOrDefault(issueKey) || delivers;
        }
    }
}
