using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Refinement;
using Tcms.Tracker.Releases;
using IssueLabelAssignmentRow = Tcms.Tracker.Persistence.IssueLabelAssignment;
using IssueLabelRow = Tcms.Tracker.Persistence.IssueLabel;
using IssueTransitionRow = Tcms.Tracker.Persistence.IssueTransition;
using RefinementItemRow = Tcms.Tracker.Persistence.RefinementItem;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Boards;

/// <summary>Reads a <see cref="ProjectCards"/>, in the same few queries however many cards. Ungated: the caller has passed the gate.</summary>
internal sealed class ProjectCardsReader(
    TcmsDbContext db, IPeopleDirectory people, ICompanyContext companyContext, LinkedCaseFacts linkedCases, IssueNeedReader needs,
    TimeProvider time)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<ProjectCards> ReadAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        var issues = await db.LiveIssues().AsNoTracking()
            .Where(issue => issue.ProjectId == projectId)
            .ToListAsync(cancellationToken);
        var issueIds = issues.Select(issue => issue.Id).ToList();
        var catalogue = await IssueCatalogue.LoadAsync(db, [projectId], cancellationToken);
        var statusIds = catalogue.Statuses.Keys.ToList();
        var transitions = await db.Set<IssueTransitionRow>().AsNoTracking()
            .Where(move => statusIds.Contains(move.FromStatusId))
            .ToListAsync(cancellationToken);
        var everyone = await people.ResolveAsync(
            CompanyId, issues.SelectMany(issue => new[] { issue.AssigneeId, issue.BlockedBy }).OfType<Guid>().ToHashSet(), cancellationToken);
        var releases = await db.Set<ReleaseRow>().AsNoTracking()
            .Where(release => release.ProjectId == projectId)
            .ToDictionaryAsync(release => release.Id, cancellationToken);

        var stacks = await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stack.ProjectId == projectId)
            .ToListAsync(cancellationToken);

        var rows = new ProjectRows(
            issues,
            catalogue,
            transitions,
            await LabelsAsync(projectId, issueIds, cancellationToken),
            everyone,
            releases.ToDictionary(release => release.Key, release => IssueViews.RefOf(release.Value)),
            await linkedCases.ForIssuesAsync(projectId, issueIds, cancellationToken),
            await db.ReviewSettingsAsync(projectId, cancellationToken),
            stacks.ToDictionary(stack => stack.Id, stack => new StackRef(stack.Id, stack.Name)),
            OpenReleasesOf(stacks, releases.Values),
            await needs.ReadAsync(issueIds, cancellationToken),
            await VerdictsAsync(issueIds, releases, stacks, cancellationToken),
            await RefinementWaitingAsync(issueIds, cancellationToken));
        return new ProjectCards(rows, userId, DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime));
    }

    private async Task<IReadOnlyDictionary<Guid, int>> RefinementWaitingAsync(
        IReadOnlyList<Guid> issueIds, CancellationToken cancellationToken) =>
        await db.Set<RefinementItemRow>().AsNoTracking()
            .Where(item => issueIds.Contains(item.IssueId) && item.Status == nameof(RefinementItemStatus.PENDING))
            .GroupBy(item => item.IssueId)
            .Select(waiting => new { IssueId = waiting.Key, Count = waiting.Count() })
            .ToDictionaryAsync(waiting => waiting.IssueId, waiting => waiting.Count, cancellationToken);

    /// <summary>Each active stack's open release, in stack order (position, then id); a stack with none is left out.</summary>
    private static IReadOnlyList<BoardOpenRelease> OpenReleasesOf(IEnumerable<StackRow> stacks, IEnumerable<ReleaseRow> releases)
    {
        var open = releases.Where(release => release.Status == nameof(ReleaseStatus.OPEN)).ToLookup(release => release.StackId);
        return stacks
            .Where(stack => stack.ArchivedAt is null)
            .OrderBy(stack => stack.Position).ThenBy(stack => stack.Id)
            .SelectMany(stack => open[stack.Id].Take(1), (stack, release) => new BoardOpenRelease(release.Id, stack.Id, stack.Name, release.Version))
            .ToList();
    }

    private async Task<IReadOnlyDictionary<Guid, CardVerdict>> VerdictsAsync(
        IReadOnlyList<Guid> issueIds,
        IReadOnlyDictionary<Guid, ReleaseRow> releases,
        IReadOnlyList<StackRow> stacks,
        CancellationToken cancellationToken)
    {
        var latest = await db.LatestVerdictsAsync(issueIds, cancellationToken);
        var stackNames = stacks.ToDictionary(stack => stack.Id, stack => stack.Name);
        return latest.ToDictionary(
            verdict => verdict.Key,
            verdict =>
            {
                var release = releases[verdict.Value.ReleaseId];
                return new CardVerdict(
                    verdict.Value.Outcome, new FailedIn(release.Id, stackNames[release.StackId], release.Version));
            });
    }

    private async Task<IReadOnlyList<(Guid IssueId, Label Label)>> LabelsAsync(
        Guid projectId, IReadOnlyList<Guid> issueIds, CancellationToken cancellationToken)
    {
        var labels = await db.Set<IssueLabelRow>().AsNoTracking()
            .Where(label => label.ProjectId == projectId)
            .OrderBy(label => label.Name).ThenBy(label => label.Id)
            .ToListAsync(cancellationToken);
        var assignments = await db.Set<IssueLabelAssignmentRow>().AsNoTracking()
            .Where(assignment => issueIds.Contains(assignment.IssueId))
            .ToListAsync(cancellationToken);
        return labels
            .Join(assignments, label => label.Id, assignment => assignment.LabelId,
                (label, assignment) => (assignment.IssueId, LabelService.View(label)))
            .ToList();
    }
}
