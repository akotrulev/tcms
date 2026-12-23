using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases.Packs;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ReleaseAreaRow = Tcms.Tracker.Persistence.ReleaseArea;
using ReleaseAreaView = Tcms.Http.Contract.ReleaseArea;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The two writes a cut release still takes (plan 041): an area's owner and name, and which part of its area an issue is in. Both
/// cost <c>project:contribute</c>.
/// </summary>
/// <remarks>Each locks the release row, so two of them take turns and neither judges parts the other is changing.</remarks>
internal sealed partial class ReleaseAreaService(
    TcmsDbContext db,
    ProjectScope scope,
    ReleaseContentsReader reader,
    PackWriteRequests packs,
    IProjectClassification classification,
    IProjectAccess access,
    IPeopleDirectory people,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<ReleaseAreaService> logger)
{
    private const string Contribute = "project:contribute";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<TrackerGate<ReleaseAreaOutcome>> SetAsync(
        Guid userId, Guid releaseId, ReleaseAreaBody body, PatchBody sent, CancellationToken cancellationToken) =>
        OnCutReleaseAsync(userId, releaseId, release => ApplySetAsync(userId, release, body, sent, cancellationToken), cancellationToken);

    public Task<TrackerGate<ReleaseAreaOutcome>> MoveAsync(
        Guid userId, Guid releaseId, string key, ReleasePartBody? body, CancellationToken cancellationToken) =>
        OnCutReleaseAsync(userId, releaseId, release => ApplyMoveAsync(userId, release, key, body, cancellationToken), cancellationToken);

    /// <summary>
    /// What a run does to its part (plan 045): <c>setReleaseArea</c> with the caller as <c>ownerId</c> where nobody is, and
    /// <c>started</c>. Nothing is saved: the caller has locked a <c>CUT</c> release and saves this with what it takes the part for.
    /// </summary>
    public async Task<AreaTake> TakeAsync(
        Guid userId, ReleaseRow release, Guid? areaId, int part, CancellationToken cancellationToken)
    {
        var lists = await ListsAsync(release.ProjectId, cancellationToken);
        var rows = await RowsAsync(release.Id, areaId, cancellationToken);
        var listed = await ListedAsync(release, cancellationToken);
        var hasIssues = listed.Any(issue => lists.LiveArea(issue.AreaId) == areaId);
        if (!hasIssues
            || ReleaseAreaRules.UnknownTarget(lists.LiveArea(areaId) == areaId, PartsOf(rows), hasIssues, part) is not null)
        {
            return new AreaTake.Unknown();
        }

        var row = rows.SingleOrDefault(each => each.Part == part);
        if (row?.OwnerId is { } owner && owner != userId)
        {
            return new AreaTake.Owned(owner);
        }

        var now = time.GetUtcNow();
        row ??= Add(release, areaId, part, userId, now);
        if (row.OwnerId is null)
        {
            row.Describe(userId, row.Name, userId, now);
        }

        row.StartTesting(now);
        return new AreaTake.Taken();
    }

    /// <summary>Whether the release has the part: a release area of it, or part 1 of an unsplit area with issues in it.</summary>
    public async Task<bool> HasPartAsync(ReleaseRow release, Guid? areaId, int part, CancellationToken cancellationToken)
    {
        var rows = await RowsAsync(release.Id, areaId, cancellationToken);
        if (rows.Count > 0)
        {
            return rows.Any(row => row.Part == part);
        }

        var lists = await ListsAsync(release.ProjectId, cancellationToken);
        return part == 1
            && lists.LiveArea(areaId) == areaId
            && (await ListedAsync(release, cancellationToken)).Any(issue => lists.LiveArea(issue.AreaId) == areaId);
    }

    private async Task<TrackerGate<ReleaseAreaOutcome>> OnCutReleaseAsync(
        Guid userId, Guid releaseId, Func<ReleaseRow, Task<ReleaseAreaOutcome>> write, CancellationToken cancellationToken) =>
        await db.Set<ReleaseRow>().AsNoTracking()
            .SingleOrDefaultAsync(release => release.Id == releaseId, cancellationToken) is { } found
            ? await scope.GatedAsync(
                userId, found.ProjectId, Contribute, _ => LockedAsync(releaseId, write, cancellationToken), cancellationToken)
            : new TrackerGate<ReleaseAreaOutcome>.Unreachable();

    private async Task<ReleaseAreaOutcome> LockedAsync(
        Guid releaseId, Func<ReleaseRow, Task<ReleaseAreaOutcome>> write, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
            await db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {releaseId} FOR NO KEY UPDATE", cancellationToken);
            if (await db.Set<ReleaseRow>().AsNoTracking()
                    .SingleOrDefaultAsync(row => row.Id == releaseId, cancellationToken) is not { } release)
            {
                return new ReleaseAreaOutcome.NotFound();
            }

            if (ReleaseAreaRules.StateRefusal(Enum.Parse<ReleaseStatus>(release.Status), release.Version) is { } refused)
            {
                return refused;
            }

            var outcome = await write(release);
            await transaction.CommitAsync(cancellationToken);
            if (outcome is ReleaseAreaOutcome.Set or ReleaseAreaOutcome.Moved)
            {
                LogChanged(release.Id, release.ProjectId, outcome.GetType().Name);
            }

            return outcome;
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ReleaseAreaOutcome.Stale();
        }
    }

    private async Task<ReleaseAreaOutcome> ApplySetAsync(
        Guid userId, ReleaseRow release, ReleaseAreaBody body, PatchBody sent, CancellationToken cancellationToken)
    {
        if (ReleaseAreaRules.InputRefusal(body, sent) is { } errors)
        {
            return new ReleaseAreaOutcome.Invalid(errors);
        }

        var part = body.Part.GetValueOrDefault();
        var lists = await ListsAsync(release.ProjectId, cancellationToken);
        var rows = await RowsAsync(release.Id, body.AreaId, cancellationToken);
        var listed = await ListedAsync(release, cancellationToken);
        if (ReleaseAreaRules.UnknownTarget(
                lists.LiveArea(body.AreaId) == body.AreaId,
                PartsOf(rows),
                listed.Any(issue => lists.LiveArea(issue.AreaId) == body.AreaId),
                part) is { } field)
        {
            return Invalid(field, "Choose an area and part this release has.");
        }

        if (body.OwnerId is { } named && !await access.CanDoAsync(named, release.ProjectId, Contribute, cancellationToken))
        {
            return Invalid("ownerId", "Choose somebody who works on this project.");
        }

        var now = time.GetUtcNow();
        var row = rows.SingleOrDefault(each => each.Part == part) ?? Add(release, body.AreaId, part, userId, now);
        var starting = body.Started == true;
        var owner = body.OwnerId ?? (starting && row.OwnerId is null ? userId : null);
        row.Describe(owner, body.Name, userId, now);
        if (starting)
        {
            row.StartTesting(now);
        }

        await db.SaveChangesAsync(cancellationToken);
        var everyone = await people.ResolveAsync(
            CompanyId, new[] { row.OwnerId }.OfType<Guid>().ToHashSet(), cancellationToken);
        var read = (await reader.ReadAsync(release, cancellationToken)).ReleaseAreas
            .SingleOrDefault(each => each.AreaId == row.AreaId && each.Part == row.Part);
        return new ReleaseAreaOutcome.Set(new ReleaseAreaView(
            row.AreaId, row.Name, row.OwnerId is { } id ? everyone.GetValueOrDefault(id) : null, row.Part,
            runCount: read?.RunCount ?? 0, running: read?.Running ?? false,
            sheetTotal: read?.SheetTotal ?? 0, sheetWritten: read?.SheetWritten ?? 0,
            Instant.Of(row.TestingStartedAt),
            read?.TestState ?? TestStateRules.AreaStateOf([], row.TestingStartedAt is not null)));
    }

    private async Task<ReleaseAreaOutcome> ApplyMoveAsync(
        Guid userId, ReleaseRow release, string key, ReleasePartBody? body, CancellationToken cancellationToken)
    {
        if (body?.Part is not { } part || part < 1)
        {
            return Invalid("part", "Send a part number of 1 or more.");
        }

        if (await db.LiveIssues().SingleOrDefaultAsync(
                issue => issue.ReleaseId == release.Id && issue.ReleaseIncludedAt != null && issue.IssueKey == key,
                cancellationToken) is not { } moved)
        {
            return new ReleaseAreaOutcome.NotFound();
        }

        var listed = await ListedAsync(release, cancellationToken);
        if (listed.All(issue => issue.Id != moved.Id))
        {
            return new ReleaseAreaOutcome.NotAReleaseIssue();
        }

        var lists = await ListsAsync(release.ProjectId, cancellationToken);
        var area = lists.LiveArea(moved.AreaId);
        var rows = await RowsAsync(release.Id, area, cancellationToken);
        var parts = PartsOf(rows);
        if (!ReleaseAreaRules.MayMoveTo(part, parts))
        {
            return Invalid("part", "Choose a part of this issue's area, or one above its highest.");
        }

        var from = CutRules.PartOf(moved.ReleasePart, moved.ReleasePartAreaId, area, parts);
        var now = time.GetUtcNow();
        foreach (var number in ReleaseAreaRules.PartsToAdd(part, parts))
        {
            rows.Add(Add(release, area, number, userId, now));
        }

        moved.GivePart((short)part, area);
        if (ReleaseAreaRules.IsEmptied(
                from,
                area,
                PartsOf(rows),
                listed.Where(issue => lists.LiveArea(issue.AreaId) == area)
                    .Select(issue => ((int?)issue.ReleasePart, issue.ReleasePartAreaId))))
        {
            db.Remove(rows.Single(row => row.Part == from));
        }

        await db.SaveChangesAsync(cancellationToken);
        var contents = await reader.ReadAsync(release, cancellationToken);
        if (part != from)
        {
            await packs.ArrivedAsync(release, contents, [moved], cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }

        return new ReleaseAreaOutcome.Moved(contents);
    }

    private async Task<SortingLists> ListsAsync(Guid projectId, CancellationToken cancellationToken) =>
        SortingLists.Of(await classification.VocabularyAsync(projectId, cancellationToken));

    /// <summary>The issues the release lists, tracked: the counted set of those in it.</summary>
    private async Task<List<IssueRow>> ListedAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        var listedIds = (await db.InReleaseIdsAsync(release, cancellationToken)).ToList();
        return await db.LiveIssues().Where(issue => listedIds.Contains(issue.Id)).ToListAsync(cancellationToken);
    }

    private Task<List<ReleaseAreaRow>> RowsAsync(Guid releaseId, Guid? areaId, CancellationToken cancellationToken) =>
        db.Set<ReleaseAreaRow>()
            .Where(row => row.ReleaseId == releaseId && row.AreaId == areaId)
            .ToListAsync(cancellationToken);

    private ReleaseAreaRow Add(ReleaseRow release, Guid? areaId, int part, Guid userId, DateTimeOffset now)
    {
        var row = ReleaseAreaRow.Create(ids.NewId(), CompanyId, release.Id, areaId, (short)part, null, userId, now);
        db.Add(row);
        return row;
    }

    private static List<int> PartsOf(IEnumerable<ReleaseAreaRow> rows) => rows.Select(row => (int)row.Part).ToList();

    private static ReleaseAreaOutcome.Invalid Invalid(string field, string message) => new(FieldErrors.One(field, message));

    [LoggerMessage(
        Level = LogLevel.Information, Message = "Areas of release {ReleaseId} of project {ProjectId} changed: {Change}")]
    private partial void LogChanged(Guid releaseId, Guid projectId, string change);
}
