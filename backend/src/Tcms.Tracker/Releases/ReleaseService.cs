using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Imports;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using StackRow = Tcms.Tracker.Persistence.Stack;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using ReleaseView = Tcms.Http.Contract.Release;
using ProjectEntity = Tcms.Project.Persistence.Project;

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
    StackService stacks,
    IPeopleDirectory people,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time) : IReleaseService
{
    private const string Contribute = "project:contribute";
    private const string VersionIndex = "uq_release_stack_version";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<TrackerGate<IReadOnlyList<ReleaseSummary>>> ListAsync(
        Guid userId, Guid projectId, Guid? stackId, ReleaseStatus? status, CancellationToken cancellationToken)
    {
        var gate = await scope.GateAsync(userId, projectId, Contribute, cancellationToken);
        if (gate is not TrackerGate<ProjectEntity>.Allowed)
        {
            return gate is TrackerGate<ProjectEntity>.Denied
                ? new TrackerGate<IReadOnlyList<ReleaseSummary>>.Denied()
                : new TrackerGate<IReadOnlyList<ReleaseSummary>>.Unreachable();
        }

        if (stackId is { } named
            && !await db.Set<StackRow>().AsNoTracking().AnyAsync(
                stack => stack.Id == named && stack.ProjectId == projectId, cancellationToken))
        {
            return new TrackerGate<IReadOnlyList<ReleaseSummary>>.Unreachable();
        }

        return new TrackerGate<IReadOnlyList<ReleaseSummary>>.Allowed(
            await SummariesAsync(projectId, stackId, status, cancellationToken));
    }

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
    /// The importer's write, un-gated, in the importer's transaction (plan 036 §2). A released source version becomes a
    /// <c>CLOSED</c> release of the project's archived "Imported" stack, made on first need; a version the stack already holds is
    /// reused. An unreleased version makes nothing: its name is the run report's, and its issues arrive with no release.
    /// </summary>
    /// <returns>The stack the releases are in and the release of each released version, by the importer's own key for it.</returns>
    public async Task<ImportedReleases> ImportReleasesAsync(
        Guid projectId, IReadOnlyList<SourceVersion> versions, Guid actorId, CancellationToken cancellationToken)
    {
        var shipped = versions.Where(version => version.Released && ReleaseRules.ImportedVersion(version.Name).Length > 0).ToList();
        if (shipped.Count == 0)
        {
            return ImportedReleases.None;
        }

        var stack = await stacks.ImportedStackAsync(projectId, actorId, cancellationToken);
        var held = await db.Set<ReleaseRow>()
            .Where(release => release.StackId == stack.Id)
            .ToListAsync(cancellationToken);
        var now = time.GetUtcNow();
        var made = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var source in shipped)
        {
            var version = ReleaseRules.ImportedVersion(source.Name);
            var release = held.FirstOrDefault(row => string.Equals(row.Version, version, StringComparison.OrdinalIgnoreCase));
            if (release is null)
            {
                release = ReleaseRow.ImportedClosed(ids.NewId(), CompanyId, projectId, stack.Id, version, actorId, now);
                db.Add(release);
                held.Add(release);
            }

            made[ImportNames.Key(source.Name)] = release.Id;
        }

        await db.SaveChangesAsync(cancellationToken);
        return new ImportedReleases(stack.Id, made);
    }

    /// <summary>Each row carries its readiness, so the list draws without a second request per release.</summary>
    private async Task<IReadOnlyList<ReleaseSummary>> SummariesAsync(
        Guid projectId, Guid? stackId, ReleaseStatus? status, CancellationToken cancellationToken)
    {
        var releases = await db.ReleasesListedAsync(projectId, stackId, status, cancellationToken);
        var figures = await FiguresAsync(releases, cancellationToken);
        var everyone = await NamedOnAsync(releases, cancellationToken);
        var testing = await TestingAsync(releases, cancellationToken);
        var summaries = new List<ReleaseSummary>();
        foreach (var release in releases)
        {
            summaries.Add(SummaryOf(
                release, figures(release), await readiness.SummaryOfAsync(release, cancellationToken), everyone, testing(release)));
        }

        return summaries;
    }

    /// <summary>A field not sent stays; one sent as <c>null</c> clears, except the version, which cannot be.</summary>
    private async Task<ReleaseOutcome> ApplyUpdateAsync(
        Guid userId, ReleaseRow release, ReleaseUpdate request, PatchBody patch, CancellationToken cancellationToken)
    {
        if (release.Status != nameof(ReleaseStatus.OPEN) && (patch.Has("version") || patch.Has("targetDate")))
        {
            return new ReleaseOutcome.Frozen(ReleaseRules.FrozenDetail(release.Version, release.Status));
        }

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
            (await db.Set<ReleaseRow>().AsNoTracking()
                .Where(other => other.StackId == release.StackId)
                .Select(other => new { other.Id, other.Version })
                .ToListAsync(cancellationToken))
            .Select(other => (other.Id, other.Version)),
            version,
            release.Id);

    /// <summary>Ungated: the caller has passed the project's gate.</summary>
    internal async Task<ReleaseView> ViewOfAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        var figures = (await FiguresAsync([release], cancellationToken))(release);
        var testing = await TestingAsync([release], cancellationToken);
        return ViewOf(release, figures, await NamedOnAsync([release], cancellationToken), testing(release));
    }

    internal static ReleaseView ViewOf(
        ReleaseRow release,
        (string StackName, int Targeting, int Included) figures,
        IReadOnlyDictionary<Guid, UserRef> everyone,
        ReleaseTesting? testing) =>
        new(
            closedAt: Instant.Of(release.ClosedAt),
            closedBy: PersonOf(everyone, release.ClosedBy),
            createdAt: Instant.Of(release.CreatedAt),
            cutAt: Instant.Of(release.CutAt),
            cutBy: PersonOf(everyone, release.CutBy),
            description: release.Description,
            id: release.Id,
            includedCount: figures.Included,
            productionAt: Instant.Of(release.ProductionAt),
            productionBy: PersonOf(everyone, release.ProductionBy),
            projectId: release.ProjectId,
            stackId: release.StackId,
            stackName: figures.StackName,
            status: Enum.Parse<ReleaseStatus>(release.Status),
            targetDate: Instant.Day(release.TargetDate),
            targetingCount: figures.Targeting,
            testing: testing,
            updatedAt: Instant.Of(release.UpdatedAt),
            version: release.Version);

    internal static ReleaseSummary SummaryOf(
        ReleaseRow release,
        (string StackName, int Targeting, int Included) figures,
        ReadinessSummary readinessSummary,
        IReadOnlyDictionary<Guid, UserRef> everyone,
        ReleaseTesting? testing) =>
        new(
            closedAt: Instant.Of(release.ClosedAt),
            closedBy: PersonOf(everyone, release.ClosedBy),
            createdAt: Instant.Of(release.CreatedAt),
            cutAt: Instant.Of(release.CutAt),
            cutBy: PersonOf(everyone, release.CutBy),
            description: release.Description,
            id: release.Id,
            includedCount: figures.Included,
            productionAt: Instant.Of(release.ProductionAt),
            productionBy: PersonOf(everyone, release.ProductionBy),
            readiness: readinessSummary,
            stackId: release.StackId,
            stackName: figures.StackName,
            status: Enum.Parse<ReleaseStatus>(release.Status),
            targetDate: Instant.Day(release.TargetDate),
            targetingCount: figures.Targeting,
            testing: testing,
            version: release.Version);

    private static UserRef? PersonOf(IReadOnlyDictionary<Guid, UserRef> everyone, Guid? userId) =>
        userId is { } id ? everyone.GetValueOrDefault(id) : null;

    /// <summary>Who cut, marked in production and closed each release.</summary>
    private Task<IReadOnlyDictionary<Guid, UserRef>> NamedOnAsync(
        IEnumerable<ReleaseRow> releases, CancellationToken cancellationToken) =>
        people.ResolveAsync(
            CompanyId,
            releases.SelectMany(release => new[] { release.CutBy, release.ProductionBy, release.ClosedBy })
                .OfType<Guid>()
                .ToHashSet(),
            cancellationToken);

    /// <summary>The testing figures of each release that has left <c>OPEN</c>; an open one has none.</summary>
    private async Task<Func<ReleaseRow, ReleaseTesting?>> TestingAsync(
        IReadOnlyCollection<ReleaseRow> releases, CancellationToken cancellationToken)
    {
        var figures = new Dictionary<Guid, ReleaseTesting>();
        var tested = releases.Where(release => release.Status != nameof(ReleaseStatus.OPEN)).ToList();
        if (tested.Count > 0)
        {
            var catalogue = await IssueCatalogue.LoadAsync(
                db, tested.Select(release => release.ProjectId).Distinct().ToList(), cancellationToken);
            foreach (var release in tested)
            {
                var issues = await ReleaseIssues.ReadAsync(db, release, cancellationToken);
                var verdicts = await db.CurrentVerdictsAsync(release.Id, cancellationToken);
                figures[release.Id] = TestStateRules.TestingOf(issues.ForTesting(verdicts, catalogue));
            }
        }

        return release => figures.GetValueOrDefault(release.Id);
    }

    /// <summary>
    /// What a release's row does not hold: its stack's name, and how many counted issues (<see cref="CountedSet"/>) only target it
    /// and how many are in it.
    /// </summary>
    private async Task<Func<ReleaseRow, (string StackName, int Targeting, int Included)>> FiguresAsync(
        IReadOnlyCollection<ReleaseRow> releases, CancellationToken cancellationToken)
    {
        Guid[] stackIds = [.. releases.Select(release => release.StackId).Distinct()];
        var names = await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stackIds.Contains(stack.Id))
            .ToDictionaryAsync(stack => stack.Id, stack => stack.Name, cancellationToken);
        var counts = new Dictionary<Guid, ReleaseCounts>();
        foreach (var release in releases)
        {
            counts[release.Id] = await db.CountsOfAsync(release, cancellationToken);
        }

        return release => (
            names.GetValueOrDefault(release.StackId, string.Empty),
            checked((int)counts[release.Id].Targeting),
            checked((int)counts[release.Id].Included));
    }
}
