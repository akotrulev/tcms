using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Imports;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using StackRow = Tcms.Tracker.Persistence.Stack;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using ReleaseView = Tcms.Http.Contract.Release;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The Java <c>ReleaseService</c>. Reads and edits cost <c>project:contribute</c>, and reads not visibility alone: an automation
/// credential sees the project and must not see its delivery plan. A release is made with its stack and left by cutting it, so
/// this service neither creates, deletes nor publishes one (plan 036 D9).
/// </summary>
internal sealed class ReleaseService(
    TcmsDbContext db,
    ProjectScope scope,
    ReadinessService readiness,
    TimeProvider time) : IReleaseService
{
    private const string Contribute = "project:contribute";
    private const string VersionIndex = "uq_release_stack_version";

    public Task<TrackerGate<IReadOnlyList<ReleaseSummary>>> ListAsync(
        Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        scope.GatedAsync(
            userId, projectId, Contribute, project => SummariesAsync(project.Id, cancellationToken), cancellationToken);

    public async Task<TrackerGate<ReleaseView>> GetAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken) =>
        await db.ReleaseByIdAsync(releaseId, cancellationToken) is { } release
            ? await scope.GatedAsync(
                userId, release.ProjectId, Contribute, _ => ViewOfAsync(release, cancellationToken), cancellationToken)
            : new TrackerGate<ReleaseView>.Unreachable();

    public async Task<TrackerGate<ReleaseOutcome>> UpdateAsync(
        Guid userId, Guid releaseId, ReleaseUpdate request, PatchBody patch, CancellationToken cancellationToken) =>
        await db.ReleaseByIdAsync(releaseId, cancellationToken) is { } release
            ? await scope.GatedAsync(
                userId,
                release.ProjectId,
                Contribute,
                _ => ApplyUpdateAsync(userId, release, request, patch, cancellationToken),
                cancellationToken)
            : new TrackerGate<ReleaseOutcome>.Unreachable();

    /// <summary>
    /// The importer's write, un-gated. Creates nothing until plan 036 B2 rewrites it: a release is a stack's now, and an imported
    /// version becomes a closed release of the archived "Imported" stack, which needs the stack service.
    /// </summary>
    /// <returns>The release of each source version, by the source's own name for it: none yet.</returns>
    public Task<IReadOnlyDictionary<string, Guid>> ImportReleasesAsync(
        Guid projectId, IReadOnlyList<SourceVersion> versions, Guid actorId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyDictionary<string, Guid>>(new Dictionary<string, Guid>());

    /// <summary>Each row carries its readiness, so the list draws without a second request per release.</summary>
    private async Task<IReadOnlyList<ReleaseSummary>> SummariesAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var releases = await db.ReleasesOfAsync(projectId, cancellationToken);
        var figures = await FiguresAsync(releases, cancellationToken);
        var summaries = new List<ReleaseSummary>();
        foreach (var release in releases)
        {
            var (stackName, targeting, included) = figures(release);
            summaries.Add(new ReleaseSummary(
                closedAt: Instant.Of(release.ClosedAt),
                createdAt: Instant.Of(release.CreatedAt),
                cutAt: Instant.Of(release.CutAt),
                description: release.Description,
                id: release.Id,
                includedCount: included,
                readiness: await readiness.SummaryOfAsync(release, cancellationToken),
                stackId: release.StackId,
                stackName: stackName,
                status: Enum.Parse<ReleaseStatus>(release.Status),
                targetDate: Instant.Day(release.TargetDate),
                targetingCount: targeting,
                version: release.Version));
        }

        return summaries;
    }

    /// <summary>A field not sent stays; one sent as <c>null</c> clears, except the version, which cannot be.</summary>
    private async Task<ReleaseOutcome> ApplyUpdateAsync(
        Guid userId, ReleaseRow release, ReleaseUpdate request, PatchBody patch, CancellationToken cancellationToken)
    {
        if (patch.Has("version"))
        {
            var version = ReleaseRules.VersionOf(request.Version);
            if (ReleaseRules.Refusal(version) is { } refused)
            {
                return refused;
            }

            if (await TakenAsync(release, version, cancellationToken))
            {
                return new ReleaseOutcome.Duplicate(version);
            }

            release.Rename(version);
        }

        release.Revise(
            patch.Has("description") ? ReleaseRules.BlankToNull(request.Description) : release.Description,
            patch.Has("targetDate") ? ReleaseRules.DayOf(request.TargetDate) : release.TargetDate,
            userId,
            time.GetUtcNow());
        return await SavedAsync(release, cancellationToken);
    }

    /// <summary>A lost <c>lock_version</c> race is <c>Stale</c>; a version another writer took first is <c>Duplicate</c>.</summary>
    private async Task<ReleaseOutcome> SavedAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ReleaseOutcome.Stale();
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: VersionIndex })
        {
            return new ReleaseOutcome.Duplicate(release.Version);
        }

        return new ReleaseOutcome.Written(await ViewOfAsync(release, cancellationToken));
    }

    private async Task<bool> TakenAsync(ReleaseRow release, string version, CancellationToken cancellationToken) =>
        ReleaseRules.Taken(
            (await db.ReleasesOfAsync(release.ProjectId, cancellationToken))
                .Where(other => other.StackId == release.StackId)
                .Select(other => (other.Id, other.Version)),
            version,
            release.Id);

    private async Task<ReleaseView> ViewOfAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        var (stackName, targeting, included) = (await FiguresAsync([release], cancellationToken))(release);
        return new ReleaseView(
            closedAt: Instant.Of(release.ClosedAt),
            createdAt: Instant.Of(release.CreatedAt),
            cutAt: Instant.Of(release.CutAt),
            description: release.Description,
            id: release.Id,
            includedCount: included,
            projectId: release.ProjectId,
            stackId: release.StackId,
            stackName: stackName,
            status: Enum.Parse<ReleaseStatus>(release.Status),
            targetDate: Instant.Day(release.TargetDate),
            targetingCount: targeting,
            updatedAt: Instant.Of(release.UpdatedAt),
            version: release.Version);
    }

    /// <summary>
    /// What a release's row does not hold: its stack's name, and how many live issues target it and are in it. A plain tally of the
    /// issues naming the release; the counted set of readiness and burn-up (no epics, no child beside its parent) is B4's.
    /// </summary>
    private async Task<Func<ReleaseRow, (string StackName, int Targeting, int Included)>> FiguresAsync(
        IReadOnlyCollection<ReleaseRow> releases, CancellationToken cancellationToken)
    {
        Guid[] stackIds = [.. releases.Select(release => release.StackId).Distinct()];
        Guid?[] releaseIds = [.. releases.Select(release => (Guid?)release.Id)];
        var names = await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stackIds.Contains(stack.Id))
            .ToDictionaryAsync(stack => stack.Id, stack => stack.Name, cancellationToken);
        var tallies = (await db.Set<IssueRow>().AsNoTracking()
                .Where(issue => issue.DeletedAt == null && releaseIds.Contains(issue.ReleaseId))
                .GroupBy(issue => new { ReleaseId = issue.ReleaseId.GetValueOrDefault(), Included = issue.ReleaseIncludedAt != null })
                .Select(group => new { group.Key.ReleaseId, group.Key.Included, Count = group.Count() })
                .ToListAsync(cancellationToken))
            .ToDictionary(tally => (tally.ReleaseId, tally.Included), tally => tally.Count);
        return release => (
            names.GetValueOrDefault(release.StackId, string.Empty),
            tallies.GetValueOrDefault((release.Id, false)),
            tallies.GetValueOrDefault((release.Id, true)));
    }
}
