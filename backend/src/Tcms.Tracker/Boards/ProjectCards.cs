using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using IssueTypeEntity = Tcms.Tracker.Persistence.IssueType;
using BoardColumnRow = Tcms.Tracker.Persistence.BoardColumn;

namespace Tcms.Tracker.Boards;

/// <summary>
/// One project's issues as card faces and backlog rows — the Java <c>BoardCardService.Facts</c>, so the board, the backlog and
/// the card answered after a move read the same derived values. Pure: <see cref="ProjectCardsReader"/> reads the rows.
/// </summary>
internal sealed class ProjectCards
{
    private readonly ProjectRows rows;
    private readonly Guid userId;
    private readonly DateOnly today;
    private readonly Dictionary<Guid, IssueRow> byId;
    private readonly ILookup<Guid, IssueRow> childrenByParent;
    private readonly ILookup<Guid, Label> labelsByIssue;
    private readonly ILookup<Guid, Guid> movesFrom;
    private readonly Dictionary<Guid, HashSet<Guid>> casesUnder = [];

    public ProjectCards(ProjectRows rows, Guid userId, DateOnly today)
    {
        this.rows = rows;
        this.userId = userId;
        this.today = today;
        byId = rows.Issues.ToDictionary(issue => issue.Id);
        childrenByParent = rows.Issues.Where(issue => issue.ParentId is not null).ToLookup(issue => issue.ParentId!.Value);
        labelsByIssue = rows.Labels.ToLookup(assigned => assigned.IssueId, assigned => assigned.Label);
        movesFrom = rows.Transitions.ToLookup(move => move.FromStatusId, move => move.ToStatusId);
        // The rank alone is not unique: two issues made in the same instant tie.
        Ordered = rows.Issues.OrderBy(issue => issue.Rank).ThenBy(issue => issue.CreatedAt).ThenBy(issue => issue.Id).ToList();
    }

    /// <summary>Every live issue in the project's rank order.</summary>
    public IReadOnlyList<IssueRow> Ordered { get; }

    public IssueStatusRow StatusOf(IssueRow issue) => rows.Catalogue.Statuses[issue.StatusId];

    public BoardIssueCard CardOf(IssueRow issue, Guid columnId, BoardScope scope)
    {
        var type = TypeOf(issue);
        var status = StatusOf(issue);
        var children = childrenByParent[issue.Id].ToList();
        var withholdDone = CloseGuard.Binds(rows.Policy, issue, userId);
        return new BoardIssueCard(
            agentEligible: issue.AgentEligible,
            allowedTransitions: IssueViews.MovesOffered(issue, movesFrom[issue.StatusId], rows.Catalogue, withholdDone),
            allStoriesDone: AllStoriesDone(type, status, children),
            assignee: AssigneeOf(issue),
            blocked: IssueViews.Blocked(rows.People, issue),
            columnId: columnId,
            countsTowardCompletion: type.CountsTowardCompletion,
            dueDate: Instant.Day(issue.DueDate),
            elsewhere: ElsewhereOf(children, scope),
            epicKey: EpicOf(issue)?.IssueKey,
            epicTitle: EpicOf(issue)?.Title,
            estimateHours: (double?)issue.EstimateHours,
            failedIn: FailedInOf(issue, status),
            hasAcceptanceCriteria: CriteriaColumn.Parse(issue.AcceptanceCriteria).Count > 0,
            iconCode: type.IconCode,
            key: issue.IssueKey,
            labels: labelsByIssue[issue.Id].ToList(),
            linkedCases: LinkedCasesOf(issue, type),
            mergeWaiting: IssueViews.MergeWaitingOf(issue),
            neededBy: rows.Needs.CardNeededByOf(issue.Id),
            needs: rows.Needs.CardNeedsOf(issue.Id),
            overdue: IssueViews.Overdue(issue, status, today),
            parentKey: ParentOf(issue)?.IssueKey,
            priority: PriorityOf(issue),
            rank: RankText(issue),
            refinementWaiting: rows.RefinementWaiting.GetValueOrDefault(issue.Id),
            releaseState: IssueViews.ReleaseStateOf(issue),
            releaseVersion: ReleaseOf(issue)?.Version,
            stack: issue.StackId is { } stackId ? rows.Stacks.GetValueOrDefault(stackId) : null,
            status: IssueCatalogue.Ref(status),
            subtaskDone: children.Count(IsDone),
            subtaskTotal: children.Count,
            title: issue.Title,
            typeLevel: IssueCatalogue.LevelOf(type),
            typeName: type.Name);
    }

    /// <summary>
    /// Every STORY- or TASK-level issue that is not done, numbered from 1 in rank order. An epic is not a row: a list carrying
    /// both it and its stories counts the same work twice.
    /// </summary>
    public IReadOnlyList<BacklogRow> Backlog(BoardCardFilter filter) =>
        Ordered
            .Where(issue => IssueCatalogue.LevelOf(TypeOf(issue)) != IssueLevel.EPIC && !IsDone(issue) && Matches(issue, filter))
            .Select((issue, index) => RowOf(issue, index + 1))
            .ToList();

    /// <summary>An OR within a category, an AND across them; an empty category does not filter.</summary>
    public bool Matches(IssueRow issue, BoardCardFilter filter) =>
        (filter.Level is null || IssueCatalogue.LevelOf(TypeOf(issue)) == filter.Level)
        && (filter.AssigneeIds.Count == 0 || (issue.AssigneeId is { } assignee && filter.AssigneeIds.Contains(assignee)))
        && (filter.Priorities.Count == 0 || filter.Priorities.Contains(PriorityOf(issue)))
        && (filter.LabelIds.Count == 0 || labelsByIssue[issue.Id].Any(label => filter.LabelIds.Contains(label.Id)))
        && (filter.ReleaseId is null || issue.ReleaseId == filter.ReleaseId)
        && (!filter.Unscheduled || issue.ReleaseId is null)
        && (filter.Blocked is not { } blocked || (issue.BlockedAt is not null) == blocked)
        && UnderEpic(issue, filter);

    /// <summary>Whether a board of <paramref name="kind"/> lists the issue at all: <see cref="BoardListing.Lists"/> over its rows.</summary>
    public bool IsListedOn(IssueRow issue, BoardKind kind)
    {
        var type = TypeOf(issue);
        return BoardListing.Lists(
            kind,
            IssueCatalogue.LevelOf(type),
            type.NeedsRefinement,
            IssueCatalogue.KindOf(StatusOf(issue)),
            ReleaseOf(issue)?.Status,
            DateOnly.FromDateTime(issue.StatusEnteredAt),
            today);
    }

    /// <summary>The open releases a board offers, given the statuses its columns claim.</summary>
    public IReadOnlyList<BoardOpenRelease> OpenReleasesFor(IEnumerable<Guid> claimedStatusIds) =>
        BoardListing.OpenReleases(
            claimedStatusIds.Any(id => IssueCatalogue.RoleOf(rows.Catalogue.Statuses[id]) == IssueStatusRole.DONE),
            rows.OpenReleases);

    /// <summary>
    /// The column's breach, or null. Counted over every issue the board lists, never the filtered cards: narrowing the view does
    /// not take work out of a column, and work the board does not show does not count against it. A column at exactly its limit is
    /// not in breach.
    /// </summary>
    /// <param name="columnOfStatus">The board's claims.</param>
    public WipBreach? BreachOf(BoardColumnRow column, IReadOnlyDictionary<Guid, Guid> columnOfStatus, BoardKind kind)
    {
        if (column.WipLimit is not { } limit)
        {
            return null;
        }

        var held = rows.Issues.Count(
            issue => columnOfStatus.TryGetValue(issue.StatusId, out var claimed) && claimed == column.Id && IsListedOn(issue, kind));
        return held > limit ? new WipBreach(column.Id, held, limit) : null;
    }

    public string TitleOfEpic(string epicKey) => rows.Issues.First(issue => issue.IssueKey == epicKey).Title;

    /// <summary>The release of a card's issue, which the card face does not carry.</summary>
    public ReleaseRef? ReleaseOfCard(string key) => ReleaseOf(rows.Issues.First(issue => issue.IssueKey == key));

    private BacklogRow RowOf(IssueRow issue, int position)
    {
        var type = TypeOf(issue);
        return new BacklogRow(
            assignee: AssigneeOf(issue),
            epicKey: EpicOf(issue)?.IssueKey,
            estimateHours: (double?)issue.EstimateHours,
            iconCode: type.IconCode,
            key: issue.IssueKey,
            labels: labelsByIssue[issue.Id].ToList(),
            position: position,
            rank: RankText(issue),
            release: ReleaseOf(issue),
            status: IssueCatalogue.Ref(StatusOf(issue)),
            title: issue.Title,
            typeLevel: IssueCatalogue.LevelOf(type),
            typeName: type.Name);
    }

    private FailedIn? FailedInOf(IssueRow issue, IssueStatusRow status) =>
        rows.Verdicts.GetValueOrDefault(issue.Id) is { } latest
        && TestStateRules.FailureStands(latest.Result, IssueCatalogue.KindOf(status))
            ? latest.Release
            : null;

    private IssueTypeEntity TypeOf(IssueRow issue) => rows.Catalogue.Types[issue.TypeId];

    private bool IsDone(IssueRow issue) => IssueCatalogue.KindOf(StatusOf(issue)) == IssueStatusKind.DONE;

    private static Priority PriorityOf(IssueRow issue) => Enum.Parse<Priority>(issue.Priority);

    private static string RankText(IssueRow issue) => issue.Rank.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private UserRef? AssigneeOf(IssueRow issue) =>
        issue.AssigneeId is { } id ? rows.People.GetValueOrDefault(id) : null;

    private ReleaseRef? ReleaseOf(IssueRow issue) =>
        issue.ReleaseId is { } id ? rows.Releases.GetValueOrDefault(id) : null;

    private IssueRow? ParentOf(IssueRow issue) => issue.ParentId is { } id ? byId.GetValueOrDefault(id) : null;

    private IssueRow? EpicOf(IssueRow issue) => IssueViews.EpicOf(ParentOf(issue), byId, rows.Catalogue);

    private bool UnderEpic(IssueRow issue, BoardCardFilter filter)
    {
        var epic = EpicOf(issue);
        return (!filter.Unparented || epic is null) && (filter.EpicKey is null || epic?.IssueKey == filter.EpicKey);
    }

    /// <summary>A nudge, never a transition (021 D-d): the epic's counted stories are done and the epic is not.</summary>
    private bool AllStoriesDone(IssueTypeEntity type, IssueStatusRow status, IReadOnlyList<IssueRow> children) =>
        IssueCatalogue.LevelOf(type) == IssueLevel.EPIC
        && IssueCatalogue.KindOf(status) != IssueStatusKind.DONE
        && EpicStatus.AllStoriesDone(children
            .Select(child => new CountedIssue(
                TypeOf(child).CountsTowardCompletion,
                IssueCatalogue.KindOf(StatusOf(child)),
                (double?)child.EstimateHours))
            .ToList());

    /// <summary>
    /// The children this board does not show, by the boards that do. The not-shown-here set, never total minus shown: a shared
    /// column puts one child on both boards.
    /// </summary>
    private IReadOnlyList<CardElsewhere> ElsewhereOf(IReadOnlyList<IssueRow> children, BoardScope scope)
    {
        var hidden = children.Where(child => !scope.ClaimedHere.Contains(child.StatusId)).ToList();
        return scope.Others
            .Select(other => new CardElsewhere(
                other.BoardId, other.BoardName, hidden.Count(child => other.StatusIds.Contains(child.StatusId))))
            .Where(reached => reached.Count > 0)
            .ToList();
    }

    /// <summary>
    /// The cases under the issue, or null when none is linked. A TASK borrows its parent story's, because linking is done on the
    /// story; only PASSED, FAILED and BLOCKED are verdicts, so the parts always sum to the total.
    /// </summary>
    private LinkedCasesSummary? LinkedCasesOf(IssueRow issue, IssueTypeEntity type)
    {
        var subject = IssueCatalogue.LevelOf(type) == IssueLevel.TASK && ParentOf(issue) is { } parent ? parent : issue;
        var cases = CasesUnder(subject);
        if (cases.Count == 0)
        {
            return null;
        }

        var kinds = cases.CountBy(caseId => rows.Linked.LastKindByCase.GetValueOrDefault(caseId, string.Empty)).ToDictionary();
        var passing = kinds.GetValueOrDefault("PASSED");
        var failing = kinds.GetValueOrDefault("FAILED");
        var blocked = kinds.GetValueOrDefault("BLOCKED");
        return new LinkedCasesSummary(
            blocked: blocked,
            failing: failing,
            notRun: cases.Count - passing - failing - blocked,
            passing: passing,
            total: cases.Count);
    }

    /// <summary>The distinct cases linked to the issue or anything beneath it: a union of ids, never a sum of counts.</summary>
    private HashSet<Guid> CasesUnder(IssueRow issue)
    {
        if (casesUnder.TryGetValue(issue.Id, out var known))
        {
            return known;
        }

        var cases = rows.Linked.CasesByIssue[issue.Id].ToHashSet();
        foreach (var child in childrenByParent[issue.Id])
        {
            cases.UnionWith(CasesUnder(child));
        }

        casesUnder[issue.Id] = cases;
        return cases;
    }
}
