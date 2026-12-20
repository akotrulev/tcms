using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases;

/// <summary>The Java <c>RoadmapService</c>: releases on a timeline with their epics inside.</summary>
internal sealed class RoadmapService(TcmsDbContext db, ProjectScope scope, ReadinessService readiness)
{
    private const string Contribute = "project:contribute";

    public Task<TrackerGate<Roadmap>> RoadmapAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        scope.GatedAsync(userId, projectId, Contribute, project => OfAsync(project.Id, cancellationToken), cancellationToken);

    private async Task<Roadmap> OfAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var releases = await db.ReleasesOfAsync(projectId, cancellationToken);
        var stacks = await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stack.ProjectId == projectId && stack.ArchivedAt == null)
            .OrderBy(stack => stack.Position).ThenBy(stack => stack.Id)
            .Select(stack => new StackRef(stack.Id, stack.Name))
            .ToListAsync(cancellationToken);
        var epics = await EpicsOfAsync(projectId, cancellationToken);
        var percentages = await readiness.PercentagesOfAsync(epics.Select(epic => epic.Id).ToList(), cancellationToken);
        var verdicts = new Dictionary<Guid, ReleaseVerdict>();
        foreach (var release in releases)
        {
            verdicts[release.Id] = (await readiness.SummaryOfAsync(release, cancellationToken)).Verdict;
        }

        return RoadmapLanes.Of(stacks, releases, epics, percentages, verdicts);
    }

    /// <summary>Every epic of the project, by start date with the dateless last, then by key number.</summary>
    private async Task<IReadOnlyList<EpicRow>> EpicsOfAsync(Guid projectId, CancellationToken cancellationToken) =>
        // backend/src/main/java/com/tcms/tracker/release/RoadmapService.java:126
        await db.Database.SqlQuery<EpicRow>(
            $"""
            SELECT i.id AS "Id", i.issue_key AS "Key", i.title AS "Title", i.start_date AS "StartDate",
                   i.target_date AS "TargetDate", s.kind AS "Kind"
              FROM issue        i
              JOIN issue_type   t ON t.id = i.type_id
              JOIN issue_status s ON s.id = i.status_id
             WHERE i.project_id = {projectId}
               AND i.deleted_at IS NULL
               AND t.level = 'EPIC'
             ORDER BY i.start_date NULLS LAST, i.key_seq
            """).ToListAsync(cancellationToken);
}
