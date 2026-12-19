using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;
using IssueLabelAssignmentRow = Tcms.Tracker.Persistence.IssueLabelAssignment;
using IssueLabelRow = Tcms.Tracker.Persistence.IssueLabel;
using IssueTransitionRow = Tcms.Tracker.Persistence.IssueTransition;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Boards;

/// <summary>Reads a <see cref="ProjectCards"/>, in the same few queries however many cards. Ungated: the caller has passed the gate.</summary>
internal sealed class ProjectCardsReader(
    TcmsDbContext db, IPeopleDirectory people, ICompanyContext companyContext, LinkedCaseFacts linkedCases, TimeProvider time)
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
            CompanyId, issues.Select(issue => issue.AssigneeId).OfType<Guid>().ToHashSet(), cancellationToken);
        var releases = await db.Set<ReleaseRow>().AsNoTracking()
            .Where(release => release.ProjectId == projectId)
            .ToDictionaryAsync(release => release.Id, cancellationToken);

        var rows = new ProjectRows(
            issues,
            catalogue,
            transitions,
            await LabelsAsync(projectId, issueIds, cancellationToken),
            everyone,
            releases.ToDictionary(release => release.Key, release => IssueViews.RefOf(release.Value)),
            await linkedCases.ForIssuesAsync(projectId, issueIds, cancellationToken),
            await db.ReviewSettingsAsync(projectId, cancellationToken));
        return new ProjectCards(rows, userId, DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime));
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
