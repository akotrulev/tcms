using Tcms.Execution.Plans;
using Tcms.Http.Contract;

namespace Tcms.Execution.Statistics;

/// <summary>
/// The arithmetic of the Java <c>PlanStatisticsService</c>, over rows already narrowed to the plan's scope. Every total is over
/// that scope, so a case no run holds is not-run rather than absent, and <c>passed + failed + blocked + skipped + notRun</c>
/// is <c>total</c> under every policy.
/// </summary>
internal static class PlanAggregation
{
    /// <summary>How long after the last result a plan's numbers are marked stale.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromDays(14);

    /// <summary>
    /// Severity, worst first: the order <see cref="AggregationPolicy.WORST"/> picks along. Something in the way ranks above a
    /// withdrawn result, which ranks above work nobody finished; skipping is a decision, so only a pass is better.
    /// </summary>
    private static readonly StatusKind[] WorstFirst =
    [
        StatusKind.FAILED,
        StatusKind.BLOCKED,
        StatusKind.RETEST,
        StatusKind.WIP,
        StatusKind.UNTESTED,
        StatusKind.SKIPPED,
        StatusKind.PASSED,
    ];

    /// <summary>A verdict was reached: what coverage, the not-run list and the trend count.</summary>
    public static bool IsVerdict(StatusKind kind) => kind is not (StatusKind.UNTESTED or StatusKind.RETEST or StatusKind.WIP);

    /// <summary>
    /// The rollup holds the latest result per case per configuration, so it can answer the two latest policies and neither of the
    /// two that need every execution.
    /// </summary>
    public static bool ServedFromRollup(AggregationPolicy policy) =>
        policy is AggregationPolicy.LATEST or AggregationPolicy.LATEST_PER_CONFIG;

    /// <summary>
    /// Whether the rollup holds every in-scope case that has a result. A cold rollup read as it stands would report an executed
    /// plan as never run. A recorded case outside the scope is absent from the rollup by design.
    /// </summary>
    public static bool IsComplete(
        IReadOnlySet<Guid> inScope, IReadOnlyList<PlanSnapshotRow> snapshot, IEnumerable<Guid> recordedCaseIds)
    {
        var snapshotted = snapshot.Select(row => row.CaseId).ToHashSet();
        return recordedCaseIds.All(caseId => !inScope.Contains(caseId) || snapshotted.Contains(caseId));
    }

    /// <summary>
    /// One row per case, per case and configuration, or every row, as the policy says. An unrecorded row never beats a recorded
    /// one: it is the absence of a result, not a later or a worse one. Ties are broken by execution id, so one request cannot
    /// answer two ways.
    /// </summary>
    public static IReadOnlyList<PlanRow> Resolve(IReadOnlyList<PlanRow> rows, AggregationPolicy policy)
    {
        if (policy == AggregationPolicy.ALL)
        {
            return rows;
        }

        var winners = new Dictionary<(Guid CaseId, Guid Configuration), PlanRow>();
        foreach (var row in rows)
        {
            var key = (row.CaseId, policy == AggregationPolicy.LATEST_PER_CONFIG ? row.ConfigurationId : Guid.Empty);
            if (!winners.TryGetValue(key, out var held) || Beats(row, held, policy))
            {
                winners[key] = row;
            }
        }

        return [.. winners.Values];
    }

    public static ResultCounts Counts(IReadOnlyList<PlanRow> contributions, int unexecuted) =>
        ExecutionViews.Tally(contributions.Select(row => (row.Kind, 1)), unexecuted);

    /// <summary>
    /// The cases carrying a verdict under any run and configuration. Independent of the policy: which of a case's results is
    /// shown does not change whether it was covered.
    /// </summary>
    public static IReadOnlySet<Guid> Covered(IReadOnlyList<PlanRow> rows) =>
        rows.Where(row => IsVerdict(row.Kind)).Select(row => row.CaseId).ToHashSet();

    /// <summary>The cases some run holds a row for, recorded or not. An unrecorded row already counts itself as not-run.</summary>
    public static IReadOnlySet<Guid> Touched(IReadOnlyList<PlanRow> rows) => rows.Select(row => row.CaseId).ToHashSet();

    public static double CoveragePercent(int covered, int scope) => scope == 0 ? 0d : covered * 100.0 / scope;

    /// <summary>
    /// Counts per environment, each resolved within its own configuration (resolving across them would hand every case to the
    /// newest run and empty the others), and each over the whole scope. A configuration with no row is absent.
    /// </summary>
    public static IReadOnlyList<ByConfiguration> ByConfiguration(
        IReadOnlyList<PlanRow> rows, AggregationPolicy policy, int scope, IReadOnlyDictionary<Guid, string> names)
    {
        var within = policy == AggregationPolicy.LATEST_PER_CONFIG ? AggregationPolicy.LATEST : policy;
        return
        [
            .. rows.GroupBy(row => row.ConfigurationId)
                .Select(group => new ByConfiguration(
                    names.GetValueOrDefault(group.Key) ?? group.Key.ToString("D"),
                    Counts(Resolve([.. group], within), scope - group.Select(row => row.CaseId).Distinct().Count())))
                .OrderBy(found => found.Configuration, StringComparer.Ordinal),
        ];
    }

    /// <summary>
    /// Counts per suite, driven by the scope so that a suite nobody ran still appears. Cases filed in no suite are one group.
    /// </summary>
    public static IReadOnlyList<BySuite> BySuite(
        IReadOnlyList<ScopedCase> scope, IReadOnlyList<PlanRow> contributions, IReadOnlySet<Guid> touched)
    {
        var byCase = contributions.ToLookup(row => row.CaseId);
        return
        [
            .. scope.GroupBy(scoped => scoped.SuiteId)
                .Select(group => new BySuite(
                    Counts([.. group.SelectMany(scoped => byCase[scoped.Id])], group.Count(scoped => !touched.Contains(scoped.Id))),
                    group.Key,
                    group.First().SuiteKey,
                    group.First().SuiteName)),
        ];
    }

    /// <summary>The cases still owed a verdict, in the scope's key order.</summary>
    public static IReadOnlyList<PlanCaseRef> NotRun(IReadOnlyList<ScopedCase> scope, IReadOnlySet<Guid> covered) =>
    [
        .. scope.Where(scoped => !covered.Contains(scoped.Id))
            .Select(scoped => new PlanCaseRef(
                scoped.Id, scoped.Key, checked((int)scoped.KeySeq), scoped.SuiteId, scoped.SuiteName, scoped.Title)),
    ];

    /// <summary>
    /// Pass rate per run over the cases that run executed, oldest first. A run's instant is its last result. The policy does not
    /// apply: it folds runs together, and this is one point per run.
    /// </summary>
    public static IReadOnlyList<Trend> TrendOf(IReadOnlyList<PlanRow> rows) =>
        Ordered(
            rows.Where(row => IsVerdict(row.Kind))
                .GroupBy(row => row.RunId)
                .Select(run => Point(
                    run.First().RunKey ?? throw new InvalidOperationException("A live plan row names no run."),
                    run.Max(row => row.ExecutedAt ?? row.RunStartedAt),
                    run.Count(row => row.Kind == StatusKind.PASSED),
                    run.Count())));

    /// <summary>The same series from the fact log's aggregate.</summary>
    public static IReadOnlyList<Trend> TrendOf(IReadOnlyList<PlanTrendRow> rows) =>
        Ordered(
            rows.Where(row => row.Executed > 0)
                .Select(row => Point(row.RunKey, Instant.Of(row.ExecutedAt), row.Passed, row.Executed)));

    public static DateTimeOffset? LatestExecutionAt(IReadOnlyList<PlanRow> rows) => rows.Max(row => row.ExecutedAt);

    /// <summary>A plan with no results is un-started, not stale.</summary>
    public static bool IsStale(DateTimeOffset? latestExecutionAt, DateTimeOffset now) =>
        latestExecutionAt is { } latest && latest < now - StaleAfter;

    /// <summary>The age of the stalest row read, or null when nothing came from a rollup.</summary>
    public static DateTimeOffset? ComputedAt(IReadOnlyList<PlanSnapshotRow> snapshot) =>
        snapshot.Count == 0 ? null : Instant.Of(snapshot.Min(row => row.UpdatedAt));

    /// <summary>
    /// What this plan's own numbers can answer. The pass rate is over the whole scope, as the counts beside it are, and is absent
    /// when there is nothing to divide by.
    /// </summary>
    public static IReadOnlyDictionary<string, double> Actuals(int passed, int total, double coveragePercent)
    {
        var actuals = new Dictionary<string, double>(StringComparer.Ordinal) { ["coverage"] = coveragePercent };
        if (total > 0)
        {
            actuals["pass_rate"] = passed * 100.0 / total;
        }

        return actuals;
    }

    private static bool Beats(PlanRow candidate, PlanRow held, AggregationPolicy policy)
    {
        var preference = policy == AggregationPolicy.WORST
            ? Severity(candidate.Kind).CompareTo(Severity(held.Kind))
            : Nullable.Compare(candidate.ExecutedAt, held.ExecutedAt);
        return preference != 0 ? preference > 0 : candidate.ExecutionId.CompareTo(held.ExecutionId) > 0;
    }

    /// <summary>Higher is kept: every verdict above every non-verdict, then the worse of the two.</summary>
    private static int Severity(StatusKind kind) =>
        (IsVerdict(kind) ? WorstFirst.Length : 0) + (WorstFirst.Length - Array.IndexOf(WorstFirst, kind));

    private static Trend Point(string runKey, DateTimeOffset? executedAt, long passed, long executed) =>
        new(
            executedAt ?? throw new InvalidOperationException($"Run {runKey} has a verdict and no instant for it."),
            PlanCriteria.OneDecimal(passed * 100.0 / executed),
            runKey);

    private static IReadOnlyList<Trend> Ordered(IEnumerable<Trend> points) =>
        [.. points.OrderBy(point => point.ExecutedAt).ThenBy(point => point.RunKey, StringComparer.Ordinal)];
}
