using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.Releases;

/// <summary>
/// One counted issue of a release, with its type and status: a row of <see cref="CountedSet"/>. <paramref name="Included"/> is
/// whether it is in the release and not only targeting it.
/// </summary>
internal sealed record ScopeRow(
    Guid Id,
    string Key,
    string Title,
    Guid TypeId,
    string TypeName,
    string Level,
    bool CountsTowardCompletion,
    Guid StatusId,
    string StatusName,
    string Kind,
    int Position,
    string? Role,
    decimal? EstimateHours,
    DateOnly? StartDate,
    DateOnly? TargetDate,
    bool Included,
    DateTime? AssignedAt)
{
    /// <summary>The release the row is counted in, by which the rows of several releases are told apart.</summary>
    public Guid ReleaseId { get; init; }

    public IssueTypeRef TypeRef() => new(CountsTowardCompletion, TypeId, Enum.Parse<IssueLevel>(Level), TypeName);

    public IssueStatusRef StatusRef() => new(StatusId, StatusKind(), StatusName, Position, ContractEnum.ParseOrNull<IssueStatusRole>(Role));

    public IssueStatusKind StatusKind() => Enum.Parse<IssueStatusKind>(Kind);

}

/// <summary>One child of an epic, as much of it as a percentage needs: a row of <c>ReadinessService.EPIC_CHILDREN</c>.</summary>
internal sealed record EpicChild(Guid ParentId, bool CountsTowardCompletion, string Kind, decimal? EstimateHours);

/// <summary>
/// The arithmetic of the Java <c>ReadinessService</c>, over <see cref="CountedSet"/>: scope is every counted issue, targeting or in,
/// and only the ones in the release are done.
/// </summary>
internal static class ReadinessRules
{
    private const string Blocked = "BLOCKED";

    public static ReleaseStories Stories(IReadOnlyCollection<ScopeRow> rows)
    {
        var targeting = rows.Where(row => !row.Included).ToList();
        return new ReleaseStories(
            done: rows.Count - targeting.Count,
            excludedSpikes: 0,
            inProgress: targeting.Count(row => row.StatusKind() != IssueStatusKind.NOT_STARTED),
            notStarted: targeting.Count(row => row.StatusKind() == IssueStatusKind.NOT_STARTED),
            total: rows.Count);
    }

    /// <summary>
    /// The test arm. With no result every count is absent rather than zero: a zero would read as a clean release.
    /// </summary>
    /// <param name="linkedCases">The live cases linked to the counted stories.</param>
    /// <param name="run">The newest run that touched them, or null.</param>
    /// <param name="resultsWithoutStack">Results posted for this version with no stack, when several stacks hold the version.</param>
    public static ReleaseTests Tests(
        int linkedCases,
        IReadOnlyCollection<VersionResult> results,
        RunRef? run,
        UserRef? executedBy,
        int resultsWithoutStack)
    {
        if (results.Count == 0)
        {
            return new ReleaseTests(
                blocked: null, executedBy: null, failed: null, hasRun: false, latestExecutedAt: null, latestRunId: null,
                latestRunName: null, linkedCases: linkedCases, passed: null, resultsWithoutStack: resultsWithoutStack, untested: null,
                withResult: null);
        }

        var tally = TallyOf(results);
        return new ReleaseTests(
            blocked: tally.Blocked,
            executedBy: executedBy,
            failed: tally.Failed,
            hasRun: true,
            latestExecutedAt: Instant.Of(run?.ExecutedAt),
            latestRunId: run?.RunId,
            latestRunName: run?.Name,
            linkedCases: linkedCases,
            passed: tally.Passed,
            resultsWithoutStack: resultsWithoutStack,
            untested: linkedCases - results.Count,
            withResult: results.Count);
    }

    /// <summary><c>NOT_TESTED</c> wins over <c>READY</c> and loses to a story that is not done.</summary>
    public static ReleaseVerdict Verdict(ReleaseStories stories, ReleaseTests tests)
    {
        var storiesDone = stories.Done == stories.Total;
        if (!tests.HasRun)
        {
            return storiesDone ? ReleaseVerdict.NOT_TESTED : ReleaseVerdict.NOT_READY;
        }

        return storiesDone && tests.Failed == 0 && tests.Blocked == 0 && tests.Untested == 0
            ? ReleaseVerdict.READY
            : ReleaseVerdict.NOT_READY;
    }

    /// <summary>
    /// The counted issues that stand between here and shipping: not in the release yet, or in it with a linked case that did not
    /// pass for this version. An untested case blocks only once something has run.
    /// </summary>
    public static IReadOnlyList<ReleaseBlocker> Blockers(
        IReadOnlyCollection<ScopeRow> rows,
        ILookup<Guid, Guid> casesByIssue,
        IReadOnlyDictionary<Guid, CaseRef> cases,
        IReadOnlyDictionary<Guid, VersionResult> results,
        bool hasRun)
    {
        var blockers = new List<ReleaseBlocker>();
        foreach (var row in rows)
        {
            var linked = casesByIssue[row.Id].Where(cases.ContainsKey).ToList();
            var ran = linked.Where(results.ContainsKey).Select(caseId => results[caseId]).ToList();
            var tally = TallyOf(ran);
            var untested = linked.Count - ran.Count;
            var unproven = hasRun && (tally.Failed > 0 || tally.Blocked > 0 || untested > 0);
            if (row.Included && !unproven)
            {
                continue;
            }

            blockers.Add(new ReleaseBlocker(
                casesBlocked: tally.Blocked,
                casesFailed: tally.Failed,
                casesPassed: tally.Passed,
                casesUntested: untested,
                failedCaseKeys: ran.Where(IsFailure).Select(result => cases[result.CaseId].Key).ToList(),
                key: row.Key,
                status: row.StatusRef(),
                title: row.Title,
                type: row.TypeRef()));
        }

        return blockers;
    }

    /// <summary>
    /// Each epic's percentage, through <see cref="Completion"/> and never beside it. Null for an epic with no children: 0% would
    /// claim no progress on work that does not exist yet.
    /// </summary>
    public static IReadOnlyDictionary<Guid, int?> Percentages(IReadOnlyCollection<Guid> epicIds, IReadOnlyCollection<EpicChild> children)
    {
        var byEpic = children.ToLookup(
            child => child.ParentId,
            child => new CountedIssue(
                child.CountsTowardCompletion, Enum.Parse<IssueStatusKind>(child.Kind), (double?)child.EstimateHours));
        return epicIds.ToDictionary(
            epicId => epicId,
            epicId => byEpic.Contains(epicId) ? Completion.Of(byEpic[epicId].ToList()).Percent : (int?)null);
    }

    private static bool IsFailure(VersionResult result) => !result.CountsAsPass && result.StatusKind != Blocked;

    private static (int Passed, int Failed, int Blocked) TallyOf(IReadOnlyCollection<VersionResult> results) => (
        results.Count(result => result.CountsAsPass),
        results.Count(IsFailure),
        results.Count(result => !result.CountsAsPass && result.StatusKind == Blocked));
}
