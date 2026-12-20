using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.Releases;

/// <summary>One issue targeting a release, with its type and status: a row of the Java <c>ReadinessService.SCOPE</c>.</summary>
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
    bool Blocking,
    decimal? EstimateHours,
    DateOnly? StartDate,
    DateOnly? TargetDate)
{
    public IssueTypeRef TypeRef() => new(CountsTowardCompletion, TypeId, Enum.Parse<IssueLevel>(Level), TypeName);

    public IssueStatusRef StatusRef() => new(Blocking, StatusId, StatusKind(), StatusName, Position);

    public IssueStatusKind StatusKind() => Enum.Parse<IssueStatusKind>(Kind);

    public bool IsEpic() => Level == nameof(IssueLevel.EPIC);

    public bool IsStory() => Level == nameof(IssueLevel.STORY);

    public bool IsCountedStory() => IsStory() && CountsTowardCompletion;
}

/// <summary>One child of an epic, as much of it as a percentage needs: a row of <c>ReadinessService.EPIC_CHILDREN</c>.</summary>
internal sealed record EpicChild(Guid ParentId, bool CountsTowardCompletion, string Kind, decimal? EstimateHours);

/// <summary>
/// The arithmetic of the Java <c>ReadinessService</c>. What counts is story-level issues of a type that counts toward completion, so
/// a spike never blocks a release and a task is not counted beside its story.
/// </summary>
internal static class ReadinessRules
{
    private const string Blocked = "BLOCKED";

    public static ReleaseStories Stories(IReadOnlyCollection<ScopeRow> rows)
    {
        var counted = rows.Where(row => row.IsCountedStory()).ToList();
        return new ReleaseStories(
            done: counted.Count(row => row.StatusKind() == IssueStatusKind.DONE),
            excludedSpikes: rows.Count(row => row.IsStory() && !row.CountsTowardCompletion),
            inProgress: counted.Count(row => row.StatusKind() == IssueStatusKind.IN_PROGRESS),
            notStarted: counted.Count(row => row.StatusKind() == IssueStatusKind.NOT_STARTED),
            total: counted.Count);
    }

    /// <summary>
    /// The test arm. With no result every count is absent rather than zero: a zero would read as a clean release.
    /// </summary>
    /// <param name="linkedCases">The live cases linked to the counted stories.</param>
    /// <param name="run">The newest run that touched them, or null.</param>
    public static ReleaseTests Tests(
        int linkedCases, IReadOnlyCollection<VersionResult> results, RunRef? run, UserRef? executedBy)
    {
        if (results.Count == 0)
        {
            return new ReleaseTests(
                blocked: null, executedBy: null, failed: null, hasRun: false, latestExecutedAt: null, latestRunId: null,
                latestRunName: null, linkedCases: linkedCases, passed: null, resultsWithoutStack: 0, untested: null, withResult: null);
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
            resultsWithoutStack: 0,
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
    /// The counted stories that stand between here and shipping: not done, or done with a linked case that did not pass for this
    /// version. An untested case blocks only once something has run.
    /// </summary>
    public static IReadOnlyList<ReleaseBlocker> Blockers(
        IReadOnlyCollection<ScopeRow> rows,
        ILookup<Guid, Guid> casesByIssue,
        IReadOnlyDictionary<Guid, CaseRef> cases,
        IReadOnlyDictionary<Guid, VersionResult> results,
        bool hasRun)
    {
        var blockers = new List<ReleaseBlocker>();
        foreach (var row in rows.Where(row => row.IsCountedStory()))
        {
            var linked = casesByIssue[row.Id].Where(cases.ContainsKey).ToList();
            var ran = linked.Where(results.ContainsKey).Select(caseId => results[caseId]).ToList();
            var tally = TallyOf(ran);
            var untested = linked.Count - ran.Count;
            var unproven = hasRun && (tally.Failed > 0 || tally.Blocked > 0 || untested > 0);
            if (row.StatusKind() == IssueStatusKind.DONE && !unproven)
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
