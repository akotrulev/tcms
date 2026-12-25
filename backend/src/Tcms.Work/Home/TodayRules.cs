using Tcms.Http.Contract;
using Tcms.Project;

namespace Tcms.Work.Home;

/// <summary>
/// Today (spec <c>docs/specs/2026-12-25-sprint-and-testing-workspace-design.md</c>): the tier of each kind, the items of testing
/// before the cut, the order and what is next. Pure.
/// </summary>
internal static class TodayRules
{
    /// <summary>The most items each of Today's two lists holds, next up aside; its total counts them all.</summary>
    public const int ListLimit = 50;

    /// <summary>1, somebody waits on you; 2, your own work is stuck; 3, to pick up.</summary>
    public static int TierOf(TodayKind kind) => kind switch
    {
        TodayKind.RETEST
            or TodayKind.CASES_TO_RUN
            or TodayKind.REVIEW_REQUESTED
            or TodayKind.RUN_CHECK
            or TodayKind.RUN_ASSUMPTION
            or TodayKind.FINDING_QUESTION
            or TodayKind.REFINEMENT_QUESTION => 1,
        TodayKind.VERDICT_FAILED
            or TodayKind.CASES_FAILED
            or TodayKind.ISSUE_BLOCKED
            or TodayKind.MERGE_WAITING
            or TodayKind.FINDING
            or TodayKind.AI_WAITING
            or TodayKind.AI_FAILED => 2,
        TodayKind.CASE_REVIEW
            or TodayKind.REFINEMENT_ITEMS
            or TodayKind.AREA_PROPOSED
            or TodayKind.CASE_PROPOSAL
            or TodayKind.AREA_UNOWNED
            or TodayKind.CLOSE_BLOCKED => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a kind of Today."),
    };

    /// <summary>A needs-you item as Today holds it.</summary>
    /// <param name="release">The release <paramref name="item"/> names; null when it names none.</param>
    public static TodayItem Of(NeedsYouItem item, TodayRelease? release)
    {
        ArgumentNullException.ThrowIfNull(item);
        var kind = Enum.Parse<TodayKind>(item.Kind.ToString());
        return new TodayItem(
            casesToRun: null,
            item.Count,
            estimatedSec: null,
            item.FindingId,
            item.IssueKey,
            kind,
            item.Owner,
            item.ProjectId,
            item.ProjectKey,
            item.ReleaseId,
            release?.Version,
            item.ReviewId,
            item.RunId,
            item.Since,
            release?.StackName,
            DayOf(release?.TargetDate),
            testRunId: null,
            TierOf(kind),
            item.Title,
            item.WaitingReason);
    }

    /// <summary>
    /// What testing an open release leaves for <paramref name="caller"/>. An issue in the release with cases to run waits on
    /// whoever ran one of its cases for that release; an issue with a failed case waits on its assignee. With nobody to wait
    /// on it is anyone's, and what waits on somebody else is left out.
    /// </summary>
    /// <param name="now">
    /// The <c>since</c> of an issue the proof dates no cause for, such as one put in the release without ever being done: it
    /// ranks as the youngest there is.
    /// </param>
    public static IEnumerable<TodayItem> Testing(Guid caller, OpenReleaseProof release, string projectKey, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(release);
        var toRun =
            from issue in release.Issues
            where issue is { Built: true, State: ProofStateOf.ToTest }
            let owner = HomeRules.OwnerOf(caller, issue.RanBy)
            where owner is not null
            let item = Tested(TodayKind.CASES_TO_RUN, owner.Value, release, projectKey, issue)
            select item with
            {
                Count = issue.CasesToRun,
                Since = issue.DoneAt ?? now,
                CasesToRun = issue.CasesToRun,
                EstimatedSec = issue.EstimatedSec,
                TestRunId = issue.OpenRunId,
            };
        var failed =
            from issue in release.Issues
            where issue.State == ProofStateOf.Failing
            let owner = HomeRules.OwnerOf(caller, HomeRules.OwnersOf(issue.AssigneeId))
            where owner is not null
            let item = Tested(TodayKind.CASES_FAILED, owner.Value, release, projectKey, issue)
            select item with { Count = issue.CasesFailed, Since = issue.FailedAt ?? now };
        return toRun.Concat(failed);
    }

    /// <summary>
    /// The two lists in rank order and what is next: the first of the reader's, else the first open one. Next up is in neither
    /// list and in its list's total.
    /// </summary>
    public static Today Ranked(IEnumerable<TodayItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var ranked = items
            .OrderBy(item => item.Tier)
            .ThenBy(item => item.TargetDate is null)
            .ThenBy(item => item.TargetDate)
            .ThenBy(item => item.Since)
            .ThenBy(item => item.ProjectKey, StringComparer.Ordinal)
            .ThenBy(item => item.Kind)
            .ThenBy(item => item.IssueKey, StringComparer.Ordinal)
            .ThenBy(item => item.Title, StringComparer.Ordinal)
            .ThenBy(item => item.ReleaseId)
            .ThenBy(item => item.RunId)
            .ThenBy(item => item.FindingId)
            .ThenBy(item => item.ReviewId)
            .ThenBy(item => item.WaitingReason)
            .ToList();
        var yours = ranked.Where(item => item.Owner == NeedsYouOwner.YOU).ToList();
        var open = ranked.Where(item => item.Owner == NeedsYouOwner.ANYONE).ToList();
        var nextIsYours = yours.Count > 0;
        return new Today(
            nextUp: (nextIsYours ? yours : open).FirstOrDefault(),
            open: open.Skip(nextIsYours ? 0 : 1).Take(ListLimit).ToList(),
            openTotal: open.Count,
            yours: yours.Skip(1).Take(ListLimit).ToList(),
            yoursTotal: yours.Count);
    }

    /// <summary>An item about one issue of an open release, before what its kind says of its cases.</summary>
    private static TodayItem Tested(
        TodayKind kind, NeedsYouOwner owner, OpenReleaseProof release, string projectKey, IssueProof issue) =>
        new(
            casesToRun: null,
            count: 0,
            estimatedSec: null,
            findingId: null,
            issue.IssueKey,
            kind,
            owner,
            release.ProjectId,
            projectKey,
            release.ReleaseId,
            release.Version,
            reviewId: null,
            runId: null,
            since: default,
            release.StackName,
            DayOf(release.TargetDate),
            testRunId: null,
            TierOf(kind),
            issue.Title,
            waitingReason: null);

    private static DateTimeOffset? DayOf(DateOnly? day) =>
        day is { } date ? new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : null;
}
