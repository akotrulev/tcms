using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases;

/// <summary>The Java <c>RoadmapService</c>: a lane per stack, its releases on a timeline with their epics inside.</summary>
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
        var epics = await db.EpicsOfAsync(projectId, cancellationToken);
        var placements = await db.EpicPlacementsOfAsync(projectId, cancellationToken);
        var percentages = await readiness.PercentagesOfAsync(epics.Select(epic => epic.Id).ToList(), cancellationToken);
        var verdicts = new Dictionary<Guid, ReleaseVerdict>();
        foreach (var release in releases)
        {
            verdicts[release.Id] = (await readiness.SummaryOfAsync(release, cancellationToken)).Verdict;
        }

        return RoadmapLanes.Of(stacks, releases, epics, placements, percentages, verdicts);
    }
}
