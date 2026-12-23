using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>A finish ready to be applied: its texts trimmed and within their limits.</summary>
/// <param name="Issues">In the order sent, each key once.</param>
internal sealed record RunFinishContent(
    IReadOnlyList<KeyValuePair<string, NamedIssue>> Issues,
    IReadOnlyList<AssumptionContent> Assumptions,
    IReadOnlyList<RunDeviation> Deviations,
    string? LeftBehind);

internal sealed record AssumptionContent(string? IssueKey, string Question, string Assumed, string? Answer);
