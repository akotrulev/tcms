using Tcms.Http.Contract;
using Tcms.Tracker.Releases;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Issues;

/// <summary>One end of a need.</summary>
/// <param name="Release">The release the issue targets or is in, or null for none.</param>
/// <param name="Failed">Whether its newest verdict in that release is a failure.</param>
internal sealed record NeedEnd(IssueRow Issue, ReleaseRow? Release, bool Failed)
{
    public NeedStage Stage => NeedCheck.StageOf(
        Release is null ? null : Enum.Parse<ReleaseStatus>(Release.Status),
        Issue.ReleaseIncludedAt is not null,
        Release?.ProductionAt is not null);

    /// <summary>The release the issue's work is in; null for one in none, a release it only targets included.</summary>
    public ReleaseRow? In => Stage == NeedStage.NOT_IN_RELEASE ? null : Release;

    public NeedSide Side => new(Issue.Id, Issue.ParentId, In?.Id, Stage, Failed);
}

/// <summary><paramref name="Needing"/> needs <paramref name="Needed"/>.</summary>
internal sealed record Need(NeedEnd Needing, NeedEnd Needed)
{
    public bool Behind => NeedCheck.Behind(Needing.Stage, Needed.Stage, Needed.Failed);
}

/// <summary>
/// The needs touching one set of issues, as <see cref="IssueNeedReader"/> read them, in the shapes the reads serve. Every list is
/// ordered by the other issue's number. Pure.
/// </summary>
internal sealed class IssueNeeds
{
    private readonly ILookup<Guid, Need> byNeeding;
    private readonly ILookup<Guid, Need> byNeeded;
    private readonly IReadOnlyDictionary<Guid, IssueStatusRow> statuses;
    private readonly IReadOnlyDictionary<Guid, StackRef> stacks;

    public IssueNeeds(
        IReadOnlyList<Need> links,
        IReadOnlyDictionary<Guid, IssueStatusRow> statuses,
        IReadOnlyDictionary<Guid, StackRef> stacks)
    {
        Links = links.OrderBy(link => link.Needing.Issue.KeySeq).ThenBy(link => link.Needed.Issue.KeySeq).ToList();
        byNeeding = Links.ToLookup(link => link.Needing.Issue.Id);
        byNeeded = Links.ToLookup(link => link.Needed.Issue.Id);
        this.statuses = statuses;
        this.stacks = stacks;
    }

    public static IssueNeeds None { get; } =
        new([], new Dictionary<Guid, IssueStatusRow>(), new Dictionary<Guid, StackRef>());

    /// <summary>Every link with an end among the issues asked, by the needing issue's number, then the needed one's.</summary>
    public IReadOnlyList<Need> Links { get; }

    public IReadOnlyList<NeedLink> NeedsOf(Guid issueId) =>
        byNeeding[issueId].Select(link => LinkTo(link.Needed, link.Behind)).ToList();

    public IReadOnlyList<NeedLink> NeededByOf(Guid issueId) =>
        byNeeded[issueId].Select(link => LinkTo(link.Needing, link.Behind)).ToList();

    public IReadOnlyList<CardNeed> CardNeedsOf(Guid issueId) =>
        byNeeding[issueId].Select(link => new CardNeed(link.Behind, link.Needed.Issue.IssueKey)).ToList();

    public IReadOnlyList<CardNeed> CardNeededByOf(Guid issueId) =>
        byNeeded[issueId].Select(link => new CardNeed(link.Behind, link.Needing.Issue.IssueKey)).ToList();

    /// <summary><see cref="Links"/>, each with both its ends.</summary>
    public IReadOnlyList<IssueNeed> Pairs() =>
        Links.Select(link => new IssueNeed(LinkTo(link.Needing, link.Behind), LinkTo(link.Needed, link.Behind))).ToList();

    private NeedLink LinkTo(NeedEnd end, bool behind) =>
        new(
            behind: behind,
            failed: end.Failed,
            key: end.Issue.IssueKey,
            mergeWaiting: IssueViews.MergeWaitingOf(end.Issue),
            releaseId: end.In?.Id,
            stack: end.Issue.StackId is { } stackId ? stacks.GetValueOrDefault(stackId) : null,
            stage: end.Stage,
            status: IssueCatalogue.Ref(statuses[end.Issue.StatusId]),
            title: end.Issue.Title,
            version: end.In?.Version);
}
