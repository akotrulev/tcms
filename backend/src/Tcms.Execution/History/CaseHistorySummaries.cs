using Tcms.Http.Contract;

namespace Tcms.Execution.History;

/// <summary>The figures of the Java <c>CaseHistoryService</c>, over results already in time order.</summary>
internal static class CaseHistorySummaries
{
    /// <param name="results">The results in scope, oldest first.</param>
    /// <param name="currentVersionNo">The version the case is on now.</param>
    /// <param name="pinnedVersion">The version every figure is about, or null for all of them.</param>
    public static CaseHistorySummary Of(IReadOnlyList<CaseResult> results, int currentVersionNo, int? pinnedVersion)
    {
        var streak = CurrentFailingStreak(results);
        return new CaseHistorySummary(
            currentVersionNo,
            results.Count,
            // Blocked, skipped and the not-run kinds are executions and neither a pass nor a failure.
            results.Count(result => result.Kind == StatusKind.FAILED),
            streak?.ExecutedAt,
            streak?.ReleaseVersion,
            Flakiness(results),
            results.Max(result => (DateTimeOffset?)result.ExecutedAt),
            results.Count(result => result.Kind == StatusKind.PASSED),
            pinnedVersion is { } version ? $"Current version (v{version})" : "All versions");
    }

    /// <summary>
    /// Pass/fail changes between neighbouring results of one version and one configuration, over all such pairs. Across versions
    /// a change is a fix or a break, across environments a finding; neither is flake. Null when no group has a pair: one result
    /// cannot alternate.
    /// </summary>
    public static double? Flakiness(IReadOnlyList<CaseResult> results)
    {
        var transitions = 0;
        var pairs = 0;
        foreach (var series in Verdicts(results).GroupBy(result => (result.CaseVersionNo, result.ConfigurationId)))
        {
            var kinds = series.Select(result => result.Kind).ToList();
            pairs += kinds.Count - 1;
            transitions += kinds.Zip(kinds.Skip(1)).Count(pair => pair.First != pair.Second);
        }

        return pairs == 0 ? null : transitions / (double)pairs;
    }

    /// <summary>
    /// The first result of the failing streak that is running now, or null when the latest pass-or-fail result passed. A blocked
    /// or skipped result neither ends the streak nor says the test works again.
    /// </summary>
    public static CaseResult? CurrentFailingStreak(IReadOnlyList<CaseResult> results) =>
        Verdicts(results).Reverse().TakeWhile(result => result.Kind == StatusKind.FAILED).LastOrDefault();

    private static IEnumerable<CaseResult> Verdicts(IReadOnlyList<CaseResult> results) =>
        results.Where(result => result.Kind is StatusKind.PASSED or StatusKind.FAILED);
}
