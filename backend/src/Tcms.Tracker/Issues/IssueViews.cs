using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using Tcms.Tracker.PullRequests;
using Tcms.Tracker.Releases;
using Tcms.Tracker.Releases.Findings;
using Tcms.Tracker.Releases.Runs;
using Tcms.Tracker.Sorting;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using PullRequestRow = Tcms.Tracker.Persistence.IssuePullRequest;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using IssueTransitionRow = Tcms.Tracker.Persistence.IssueTransition;
using IssueView = Tcms.Http.Contract.Issue;
using IssueWatcherRow = Tcms.Tracker.Persistence.IssueWatcher;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Issues;

/// <summary>
/// The one assembly of an issue on the wire — the Java <c>IssueService.viewOf</c> and <c>summaries</c>, and
/// <c>WatcherService.watchersOf</c>. Ungated: the caller has passed the project gate.
/// </summary>
internal sealed class IssueViews(
    TcmsDbContext db, IssueFiles files,
    FindingFiles findingFiles,
    FindingReader findings,
    IssueNeedReader needReader,
    ReleaseCheckViews checkViews,
    RunReader runs,
    IPeopleDirectory people,
    IProjectClassification classification,
    ICompanyContext companyContext,
    TimeProvider time)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    /// <summary>One issue with its children, watchers and the moves this caller may make.</summary>
    public async Task<IssueView> ViewOfAsync(Guid userId, IssueRow issue, ProjectEntity project, CancellationToken cancellationToken)
    {
        var catalogue = await IssueCatalogue.LoadAsync(db, [project.Id], cancellationToken);
        var type = catalogue.Types[issue.TypeId];
        var status = catalogue.Statuses[issue.StatusId];
        var children = await db.LiveIssues().AsNoTracking()
            .Where(child => child.ParentId == issue.Id)
            .OrderBy(child => child.KeySeq)
            .ToListAsync(cancellationToken);
        var ancestors = await AncestorsOfAsync([issue], catalogue, cancellationToken);
        var parent = issue.ParentId is { } parentId ? ancestors.GetValueOrDefault(parentId) : null;
        var epic = EpicOf(parent, ancestors, catalogue);

        var everyone = await PeopleAsync(
            children.SelectMany(child => new[] { child.AssigneeId, child.BlockedBy })
                .Append(issue.AssigneeId).Append(issue.ReporterId).Append(issue.BlockedBy),
            cancellationToken);
        var releases = await ReleasesAsync(children.Append(issue), cancellationToken);
        var stacks = await StacksAsync(children.Append(issue), cancellationToken);
        var vocabulary = SortingVocabulary.Of(await classification.VocabularyAsync(project.Id, cancellationToken));
        var today = Today;
        var needs = await needReader.ReadAsync([issue.Id], cancellationToken);
        var (foundHere, loggedHere) = await findings.OfIssueAsync(project.Id, issue.Id, cancellationToken);
        var completion = IssueCatalogue.LevelOf(type) == IssueLevel.EPIC
            ? Completion.Of(children
                .Select(child => new CountedIssue(
                    catalogue.Types[child.TypeId].CountsTowardCompletion,
                    IssueCatalogue.KindOf(catalogue.Statuses[child.StatusId]),
                    (double?)child.EstimateHours))
                .ToList())
            : null;

        return new IssueView(
            acceptanceCriteria: CriteriaColumn.Parse(issue.AcceptanceCriteria),
            agentEligible: issue.AgentEligible,
            allowedTransitions: await AllowedTransitionsAsync(userId, issue, catalogue, cancellationToken),
            area: SortingValue(vocabulary.Areas, issue.AreaId),
            assignee: Person(everyone, issue.AssigneeId),
            attachments: await AttachmentsOfAsync(issue, cancellationToken),
            audience: SortingValue(vocabulary.Audiences, issue.AudienceId),
            blocked: Blocked(everyone, issue),
            branchName: BranchName.Of(issue.IssueKey, issue.Title),
            children: children.Select(child => Summary(child, project, catalogue, everyone, releases, stacks, issue, epic, today)).ToList(),
            completion: completion,
            createdAt: Instant.Of(issue.CreatedAt),
            description: issue.Description,
            doneAt: Instant.Of(issue.DoneAt),
            dueDate: Instant.Day(issue.DueDate),
            epicKey: epic?.IssueKey,
            epicTitle: epic?.Title,
            estimateHours: (double?)issue.EstimateHours,
            findings: foundHere,
            key: issue.IssueKey,
            loggedFrom: loggedHere,
            mergeWaiting: MergeWaitingOf(issue),
            mustTest: issue.MustTest,
            neededBy: needs.NeededByOf(issue.Id),
            needs: needs.NeedsOf(issue.Id),
            overdue: Overdue(issue, status, today),
            parentKey: parent?.IssueKey,
            parentTitle: parent?.Title,
            priority: Enum.Parse<Priority>(issue.Priority),
            projectId: project.Id,
            projectKey: project.Key,
            proposedArea: issue.ProposedArea,
            prUrl: issue.PrUrl,
            pullRequests: await PullRequestsOfAsync(issue.Id, cancellationToken),
            release: Release(releases, issue.ReleaseId),
            releaseState: ReleaseStateOf(issue),
            reporter: Person(everyone, issue.ReporterId),
            seq: issue.KeySeq,
            sortingPending: issue.SortRequestedAt is not null && issue.SortAttempts < SortRequest.MaxAttempts,
            stack: Stack(stacks, issue.StackId),
            stackId: issue.StackId,
            startDate: Instant.Day(issue.StartDate),
            status: IssueCatalogue.Ref(status),
            statusEnteredAt: Instant.Of(issue.StatusEnteredAt),
            suggested: SortingMarks.Suggested(SortingState.Of(issue), vocabulary),
            summary: issue.Summary,
            targetDate: Instant.Day(issue.TargetDate),
            title: issue.Title,
            type: IssueCatalogue.Ref(type),
            updatedAt: Instant.Of(issue.UpdatedAt),
            verdicts: await runs.WithEvidenceAsync(
                children.Select(child => child.Id).Append(issue.Id).ToList(),
                await checkViews.VerdictsAsync(
                    issue.IssueKey, await db.VerdictsOn(issue.Id).ToListAsync(cancellationToken), cancellationToken),
                cancellationToken),
            watchers: await WatchersOfAsync(issue.Id, cancellationToken));
    }

    /// <summary>The issue's own files and its comments', then those of the findings logged to it, at the issue's address.</summary>
    private async Task<IReadOnlyList<Attachment>> AttachmentsOfAsync(IssueRow issue, CancellationToken cancellationToken) =>
    [
        .. await files.OfIssueAsync(issue.Id, issue.IssueKey, cancellationToken),
        .. await files.ViewsAsync(
            await findingFiles.LoggedToAsync(issue.Id, cancellationToken),
            file => IssueFiles.Url(issue.IssueKey, file.Id), cancellationToken),
    ];

    /// <summary>The pull requests that name one issue, the most recently updated first.</summary>
    public async Task<IReadOnlyList<IssuePullRequest>> PullRequestsOfAsync(Guid issueId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<PullRequestRow>().AsNoTracking()
            .Where(link => link.IssueId == issueId)
            .OrderByDescending(link => link.GithubUpdatedAt).ThenBy(link => link.Id)
            .ToListAsync(cancellationToken);
        return rows
            .Select(link => new IssuePullRequest(
                link.AuthorLogin, link.BaseBranch, link.Delivers, link.FromFork, link.IntoDefault, link.Number, link.RepositoryName,
                Enum.Parse<PullRequestState>(link.State), link.Title, Instant.Of(link.GithubUpdatedAt), link.Url))
            .ToList();
    }

    /// <summary>Why a merged pull request has not finished the issue, or null; the issue's page and its card say the same.</summary>
    internal static MergeWaitingReason? MergeWaitingOf(IssueRow issue) => ContractEnum.ParseOrNull<MergeWaitingReason>(issue.MergeWaiting);

    /// <summary>Rows of one project as the work table renders them, in the order given.</summary>
    public async Task<IReadOnlyList<IssueSummary>> SummariesAsync(
        IReadOnlyList<IssueRow> issues, ProjectEntity project, IssueCatalogue catalogue, CancellationToken cancellationToken)
    {
        var ancestors = await AncestorsOfAsync(issues, catalogue, cancellationToken);
        var everyone = await PeopleAsync(
            issues.SelectMany(issue => new[] { issue.AssigneeId, issue.BlockedBy }), cancellationToken);
        var releases = await ReleasesAsync(issues, cancellationToken);
        var stacks = await StacksAsync(issues, cancellationToken);
        var today = Today;
        return issues
            .Select(issue =>
            {
                var parent = issue.ParentId is { } parentId ? ancestors.GetValueOrDefault(parentId) : null;
                return Summary(
                    issue, project, catalogue, everyone, releases, stacks, parent, EpicOf(parent, ancestors, catalogue), today);
            })
            .ToList();
    }

    /// <summary>The people following one issue, in the order they started.</summary>
    public async Task<IReadOnlyList<UserRef>> WatchersOfAsync(Guid issueId, CancellationToken cancellationToken)
    {
        var following = await db.Set<IssueWatcherRow>()
            .Where(watcher => watcher.IssueId == issueId)
            .OrderBy(watcher => watcher.CreatedAt).ThenBy(watcher => watcher.UserId)
            .Select(watcher => watcher.UserId)
            .ToListAsync(cancellationToken);
        var everyone = await PeopleAsync(following.Select(userId => (Guid?)userId), cancellationToken);
        return following.Where(everyone.ContainsKey).Select(userId => everyone[userId]).ToList();
    }

    private async Task<IReadOnlyList<IssueStatusRef>> AllowedTransitionsAsync(
        Guid userId, IssueRow issue, IssueCatalogue catalogue, CancellationToken cancellationToken)
    {
        var withholdDone = CloseGuard.Binds(await db.ReviewSettingsAsync(issue.ProjectId, cancellationToken), issue, userId);
        var targets = await db.Set<IssueTransitionRow>()
            .Where(move => move.FromStatusId == issue.StatusId)
            .Select(move => move.ToStatusId)
            .ToListAsync(cancellationToken);
        return MovesOffered(issue, targets, catalogue, withholdDone);
    }

    /// <summary>
    /// The workflow's moves from where the issue stands, less the <c>DONE</c> targets the close guard withholds. A card and the issue's own page offer this one answer.
    /// </summary>
    /// <param name="targets">The workflow's moves from the issue's status.</param>
    internal static IReadOnlyList<IssueStatusRef> MovesOffered(
        IssueRow issue, IEnumerable<Guid> targets, IssueCatalogue catalogue, bool withholdDone) =>
        targets
            .Select(target => catalogue.Statuses.GetValueOrDefault(target))
            .OfType<IssueStatusRow>()
            .Where(status => !withholdDone || IssueCatalogue.KindOf(status) != IssueStatusKind.DONE)
            .DistinctBy(status => status.Id)
            .OrderBy(status => status.Position).ThenBy(status => status.Id)
            .Select(IssueCatalogue.Ref)
            .ToList();

    private static IssueSummary Summary(
        IssueRow issue,
        ProjectEntity project,
        IssueCatalogue catalogue,
        IReadOnlyDictionary<Guid, UserRef> everyone,
        IReadOnlyDictionary<Guid, ReleaseRef> releases,
        IReadOnlyDictionary<Guid, StackRef> stacks,
        IssueRow? parent,
        IssueRow? epic,
        DateOnly today)
    {
        var status = catalogue.Statuses[issue.StatusId];
        return new IssueSummary(
            agentEligible: issue.AgentEligible,
            assignee: Person(everyone, issue.AssigneeId),
            blocked: Blocked(everyone, issue),
            dueDate: Instant.Day(issue.DueDate),
            epicKey: epic?.IssueKey,
            epicTitle: epic?.Title,
            estimateHours: (double?)issue.EstimateHours,
            key: issue.IssueKey,
            overdue: Overdue(issue, status, today),
            parentKey: parent?.IssueKey,
            projectId: project.Id,
            projectKey: project.Key,
            release: Release(releases, issue.ReleaseId),
            releaseState: ReleaseStateOf(issue),
            stack: Stack(stacks, issue.StackId),
            status: IssueCatalogue.Ref(status),
            title: issue.Title,
            type: IssueCatalogue.Ref(catalogue.Types[issue.TypeId]));
    }

    /// <summary>Server-side, on the server's day: a finished issue is never overdue.</summary>
    internal static bool Overdue(IssueRow issue, IssueStatusRow status, DateOnly today) =>
        issue.DueDate < today && IssueCatalogue.KindOf(status) != IssueStatusKind.DONE;

    /// <summary>The issues' parents, and the parents of those that are not epics, in two reads. Deleted rows included.</summary>
    private async Task<IReadOnlyDictionary<Guid, IssueRow>> AncestorsOfAsync(
        IReadOnlyList<IssueRow> issues, IssueCatalogue catalogue, CancellationToken cancellationToken)
    {
        var parents = await ByIdAsync(issues.Select(issue => issue.ParentId), cancellationToken);
        var grandparents = await ByIdAsync(
            parents.Where(parent => !IsEpic(parent, catalogue)).Select(parent => parent.ParentId), cancellationToken);
        return parents.Concat(grandparents).DistinctBy(issue => issue.Id).ToDictionary(issue => issue.Id);
    }

    private async Task<List<IssueRow>> ByIdAsync(IEnumerable<Guid?> ids, CancellationToken cancellationToken)
    {
        var wanted = ids.OfType<Guid>().Distinct().ToList();
        return wanted.Count == 0
            ? []
            : await db.Set<IssueRow>().AsNoTracking().Where(issue => wanted.Contains(issue.Id)).ToListAsync(cancellationToken);
    }

    /// <summary>A story's epic is its parent; a task's is its parent's parent. The depth rule bounds the walk.</summary>
    internal static IssueRow? EpicOf(IssueRow? parent, IReadOnlyDictionary<Guid, IssueRow> ancestors, IssueCatalogue catalogue)
    {
        if (parent is null || IsEpic(parent, catalogue))
        {
            return parent;
        }

        return parent.ParentId is { } above && ancestors.GetValueOrDefault(above) is { } grandparent && IsEpic(grandparent, catalogue)
            ? grandparent
            : null;
    }

    private static bool IsEpic(IssueRow issue, IssueCatalogue catalogue) =>
        catalogue.Types.GetValueOrDefault(issue.TypeId) is { } type && IssueCatalogue.LevelOf(type) == IssueLevel.EPIC;

    private Task<IReadOnlyDictionary<Guid, UserRef>> PeopleAsync(IEnumerable<Guid?> ids, CancellationToken cancellationToken) =>
        people.ResolveAsync(CompanyId, ids.OfType<Guid>().ToHashSet(), cancellationToken);

    private async Task<IReadOnlyDictionary<Guid, ReleaseRef>> ReleasesAsync(
        IEnumerable<IssueRow> issues, CancellationToken cancellationToken)
    {
        var wanted = issues.Select(issue => issue.ReleaseId).OfType<Guid>().Distinct().ToList();
        if (wanted.Count == 0)
        {
            return new Dictionary<Guid, ReleaseRef>();
        }

        var rows = await db.Set<ReleaseRow>().AsNoTracking()
            .Where(release => wanted.Contains(release.Id))
            .ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.Id, RefOf);
    }

    private async Task<IReadOnlyDictionary<Guid, StackRef>> StacksAsync(
        IEnumerable<IssueRow> issues, CancellationToken cancellationToken)
    {
        var wanted = issues.Select(issue => issue.StackId).OfType<Guid>().Distinct().ToList();
        if (wanted.Count == 0)
        {
            return new Dictionary<Guid, StackRef>();
        }

        return await db.Set<StackRow>().AsNoTracking()
            .Where(stack => wanted.Contains(stack.Id))
            .ToDictionaryAsync(stack => stack.Id, stack => new StackRef(stack.Id, stack.Name), cancellationToken);
    }

    internal static ReleaseRef RefOf(ReleaseRow release) =>
        new(release.Id, Enum.Parse<ReleaseStatus>(release.Status), Instant.Day(release.TargetDate), release.Version);

    /// <summary>Targeting until the issue's work is in the release, then in; null for an issue in no release.</summary>
    internal static IssueReleaseState? ReleaseStateOf(IssueRow issue) =>
        issue.ReleaseId is null ? null : issue.ReleaseIncludedAt is null ? IssueReleaseState.TARGETING : IssueReleaseState.IN;

    private static StackRef? Stack(IReadOnlyDictionary<Guid, StackRef> stacks, Guid? stackId) =>
        stackId is { } id ? stacks.GetValueOrDefault(id) : null;

    /// <summary>The Blocked mark as the contract has it, or null for an issue that is not blocked.</summary>
    internal static IssueBlock? Blocked(IReadOnlyDictionary<Guid, UserRef> everyone, IssueRow issue) =>
        issue.BlockedAt is { } at && issue.BlockedReason is { } reason
            ? new IssueBlock(Person(everyone, issue.BlockedBy), reason, Instant.Of(at))
            : null;

    private static UserRef? Person(IReadOnlyDictionary<Guid, UserRef> everyone, Guid? userId) =>
        userId is { } id ? everyone.GetValueOrDefault(id) : null;

    private static IssueSortingValue? SortingValue(IReadOnlyDictionary<Guid, string> names, Guid? id) =>
        id is { } value && names.TryGetValue(value, out var name) ? new IssueSortingValue(value, name) : null;

    private static ReleaseRef? Release(IReadOnlyDictionary<Guid, ReleaseRef> releases, Guid? releaseId) =>
        releaseId is { } id ? releases.GetValueOrDefault(id) : null;
}
