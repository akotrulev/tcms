using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Imports;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using ReleaseView = Tcms.Http.Contract.Release;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The Java <c>ReleaseService</c>. Reads and edits cost <c>project:contribute</c>, and reads not visibility alone: an automation
/// credential sees the project and must not see its delivery plan. Cutting (publishing) a release is <c>release:cut</c>.
/// </summary>
internal sealed class ReleaseService(
    TcmsDbContext db,
    ProjectScope scope,
    ReadinessService readiness,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time) : IReleaseService
{
    private const string Contribute = "project:contribute";
    private const string Cut = "release:cut";
    private const string VersionIndex = "uq_release_version";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<TrackerGate<IReadOnlyList<ReleaseSummary>>> ListAsync(
        Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        scope.GatedAsync(
            userId, projectId, Contribute, project => SummariesAsync(project.Id, cancellationToken), cancellationToken);

    public async Task<TrackerGate<ReleaseView>> GetAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken) =>
        await db.ReleaseByIdAsync(releaseId, cancellationToken) is { } release
            ? await scope.GatedAsync(
                userId, release.ProjectId, Contribute, _ => Task.FromResult(ViewOf(release)), cancellationToken)
            : new TrackerGate<ReleaseView>.Unreachable();

    public Task<TrackerGate<ReleaseOutcome>> CreateAsync(
        Guid userId, Guid projectId, ReleaseInput input, CancellationToken cancellationToken) =>
        scope.GatedAsync(
            userId, projectId, Contribute, project => ApplyCreateAsync(userId, project.Id, input, cancellationToken), cancellationToken);

    public Task<TrackerGate<ReleaseOutcome>> UpdateAsync(
        Guid userId, Guid releaseId, ReleaseUpdate request, PatchBody patch, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, Contribute, release => ApplyUpdateAsync(userId, release, request, patch, cancellationToken),
            cancellationToken);

    /// <summary>The issues pointing at it lose their target (<c>ON DELETE SET NULL</c>): a release is a plan and owns no work.</summary>
    public Task<TrackerGate<ReleaseOutcome>> DeleteAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, Contribute, release => ApplyDeleteAsync(release, cancellationToken), cancellationToken);

    public async Task<TrackerGate<ReleaseOutcome>> PublishAsync(
        Guid userId, Guid releaseId, CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.ReleasePublishSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var gate = await OnReleaseAsync(
                userId, releaseId, Cut, release => ApplyPublishAsync(userId, release, activity, cancellationToken),
                cancellationToken);
            if (gate is TrackerGate<ReleaseOutcome>.Allowed allowed)
            {
                activity?.SetTag(TelemetryAttributes.Outcome, allowed.Value.GetType().Name.ToLowerInvariant());
            }

            return gate;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>
    /// The importer's write, un-gated: a role may import without managing releases, so the import's own gate is the one that
    /// counts. A version the project already has is reused, without regard to case, and is never renamed or republished. A
    /// new one is added to the caller's unit of work, which saves it, and published when the source says it shipped.
    /// </summary>
    /// <returns>The release of each source version, by the source's own name for it without regard to case.</returns>
    public async Task<IReadOnlyDictionary<string, Guid>> ImportReleasesAsync(
        Guid projectId, IReadOnlyList<SourceVersion> versions, Guid actorId, CancellationToken cancellationToken)
    {
        var held = (await db.ReleasesOfAsync(projectId, cancellationToken))
            .ToDictionary(release => release.Version, release => release.Id, StringComparer.OrdinalIgnoreCase);
        var bySourceName = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var version in versions)
        {
            var stored = ReleaseRules.ImportedVersion(version.Name);
            if (!held.TryGetValue(stored, out var releaseId))
            {
                releaseId = AddImported(projectId, stored, version.Released, actorId);
                held.Add(stored, releaseId);
            }

            bySourceName[ReleaseRules.VersionOf(version.Name)] = releaseId;
        }

        return bySourceName;
    }

    private Guid AddImported(Guid projectId, string version, bool released, Guid actorId)
    {
        var now = time.GetUtcNow();
        var release = ReleaseRow.Create(ids.NewId(), CompanyId, projectId, version, null, null, actorId, now);
        if (released)
        {
            release.Publish(actorId, now);
        }

        db.Add(release);
        return release.Id;
    }

    /// <summary>
    /// The release first, then the gate on the project that owns it: an id that names no release cannot be told 403 without
    /// inventing which project it failed on.
    /// </summary>
    private async Task<TrackerGate<ReleaseOutcome>> OnReleaseAsync(
        Guid userId,
        Guid releaseId,
        string permission,
        Func<ReleaseRow, Task<ReleaseOutcome>> write,
        CancellationToken cancellationToken) =>
        await db.ReleaseByIdAsync(releaseId, cancellationToken) is { } release
            ? await scope.GatedAsync(userId, release.ProjectId, permission, _ => write(release), cancellationToken)
            : new TrackerGate<ReleaseOutcome>.Unreachable();

    /// <summary>Each row carries its readiness, so the list draws without a second request per release.</summary>
    private async Task<IReadOnlyList<ReleaseSummary>> SummariesAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var summaries = new List<ReleaseSummary>();
        foreach (var release in await db.ReleasesOfAsync(projectId, cancellationToken))
        {
            summaries.Add(new ReleaseSummary(
                createdAt: Instant.Of(release.CreatedAt),
                description: release.Description,
                id: release.Id,
                readiness: await readiness.SummaryOfAsync(release, cancellationToken),
                releasedAt: Instant.Of(release.ReleasedAt),
                status: Enum.Parse<ReleaseStatus>(release.Status),
                targetDate: Instant.Day(release.TargetDate),
                version: release.Version));
        }

        return summaries;
    }

    private async Task<ReleaseOutcome> ApplyCreateAsync(
        Guid userId, Guid projectId, ReleaseInput input, CancellationToken cancellationToken)
    {
        var version = ReleaseRules.VersionOf(input.Version);
        if (ReleaseRules.Refusal(version) is { } refused)
        {
            return refused;
        }

        if (await TakenAsync(projectId, version, null, cancellationToken))
        {
            return new ReleaseOutcome.Duplicate(version);
        }

        var release = ReleaseRow.Create(
            ids.NewId(), CompanyId, projectId, version, ReleaseRules.BlankToNull(input.Description),
            ReleaseRules.DayOf(input.TargetDate), userId, time.GetUtcNow());
        db.Add(release);
        return await SavedAsync(release, cancellationToken);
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

            if (await TakenAsync(release.ProjectId, version, release.Id, cancellationToken))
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

    private async Task<ReleaseOutcome> ApplyDeleteAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        db.Remove(release);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ReleaseOutcome.Stale();
        }

        return new ReleaseOutcome.Deleted();
    }

    private async Task<ReleaseOutcome> ApplyPublishAsync(
        Guid userId, ReleaseRow release, Activity? activity, CancellationToken cancellationToken)
    {
        activity?.SetTag(TelemetryAttributes.ProjectId, release.ProjectId);
        if (!release.Publish(userId, time.GetUtcNow()))
        {
            return new ReleaseOutcome.Written(ViewOf(release));
        }

        var saved = await SavedAsync(release, cancellationToken);
        if (saved is ReleaseOutcome.Written)
        {
            TrackerTelemetry.ReleasesPublished.Add(1);
        }

        return saved;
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

        return new ReleaseOutcome.Written(ViewOf(release));
    }

    private async Task<bool> TakenAsync(Guid projectId, string version, Guid? excluding, CancellationToken cancellationToken) =>
        ReleaseRules.Taken(
            (await db.ReleasesOfAsync(projectId, cancellationToken)).Select(release => (release.Id, release.Version)),
            version,
            excluding);

    private static ReleaseView ViewOf(ReleaseRow release) => new(
        createdAt: Instant.Of(release.CreatedAt),
        description: release.Description,
        id: release.Id,
        projectId: release.ProjectId,
        releasedAt: Instant.Of(release.ReleasedAt),
        status: Enum.Parse<ReleaseStatus>(release.Status),
        targetDate: Instant.Day(release.TargetDate),
        updatedAt: Instant.Of(release.UpdatedAt),
        version: release.Version);
}
