using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ReleaseAreaRow = Tcms.Tracker.Persistence.ReleaseArea;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The cut of a stack's open release (plan 041 §2): its preview, the one transaction that freezes it and opens the next, and the
/// read of a release's contents. The preview and the cut cost <c>release:cut</c>, the contents <c>project:contribute</c>.
/// </summary>
/// <remarks>
/// The cut locks in this order: the stack (share, so an archive, which takes it for update, cannot interleave), the release row for
/// update, then the release's issues.
/// </remarks>
internal sealed partial class ReleaseCutService(
    TcmsDbContext db,
    ProjectScope scope,
    ReleaseService releases,
    ReleaseContentsReader reader,
    TrackerAudit audit,
    IOutbox outbox,
    IProjectClassification classification,
    IReleaseAreaLimits limits,
    IProjectAccess access,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<ReleaseCutService> logger)
{
    private const string Cut = "release:cut";
    private const string Contribute = "project:contribute";
    private const string VersionIndex = "uq_release_stack_version";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<TrackerGate<CutOutcome>> PreviewAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken) =>
        OnReleaseAsync(userId, releaseId, Cut, release => PreviewOfAsync(release, cancellationToken), cancellationToken);

    public Task<TrackerGate<ReleaseContents>> ContentsAsync(Guid userId, Guid releaseId, CancellationToken cancellationToken) =>
        OnReleaseAsync(userId, releaseId, Contribute, release => reader.ReadAsync(release, cancellationToken), cancellationToken);

    public async Task<TrackerGate<CutOutcome>> CutAsync(
        Guid userId, Guid releaseId, CutBody? body, CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.ReleaseCutSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var gate = await OnReleaseAsync(
                userId,
                releaseId,
                Cut,
                release =>
                {
                    activity?.SetTag(TelemetryAttributes.ProjectId, release.ProjectId);
                    return ApplyAsync(userId, release, body, cancellationToken);
                },
                cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, OutcomeName(gate));
            return gate;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    internal static string OutcomeName(TrackerGate<CutOutcome> gate) => gate switch
    {
        TrackerGate<CutOutcome>.Allowed { Value: CutOutcome.Done } => "cut",
        TrackerGate<CutOutcome>.Allowed { Value: CutOutcome.Stale } => "stale",
        TrackerGate<CutOutcome>.Allowed => "refused",
        TrackerGate<CutOutcome>.Denied => "denied",
        _ => "unreachable",
    };

    /// <summary>The release untracked, then the gate on its project: what a lock later protects is read again.</summary>
    private async Task<TrackerGate<T>> OnReleaseAsync<T>(
        Guid userId, Guid releaseId, string permission, Func<ReleaseRow, Task<T>> work, CancellationToken cancellationToken) =>
        await db.Set<ReleaseRow>().AsNoTracking()
            .SingleOrDefaultAsync(release => release.Id == releaseId, cancellationToken) is { } found
            ? await scope.GatedAsync(userId, found.ProjectId, permission, _ => work(found), cancellationToken)
            : new TrackerGate<T>.Unreachable();

    private async Task<CutOutcome> PreviewOfAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        if (release.Status != nameof(ReleaseStatus.OPEN))
        {
            return new CutOutcome.Refused(new CutDecision.NotOpen());
        }

        var ofTheStack = await db.Set<ReleaseRow>().AsNoTracking()
            .Where(other => other.StackId == release.StackId)
            .ToListAsync(cancellationToken);
        var waiting = await db.LiveIssues().AsNoTracking()
            .Where(issue => issue.ProjectId == release.ProjectId
                && issue.MergeWaiting != null
                && (issue.StackId == null || issue.StackId == release.StackId))
            .OrderBy(issue => issue.KeySeq)
            .ToListAsync(cancellationToken);
        var counts = await db.CountsOfAsync(release, cancellationToken);
        var (contents, needs) = await reader.ReadWithNeedsAsync(release, cancellationToken);
        return new CutOutcome.Previewed(new CutPreview(
            contents: contents,
            inTesting: ofTheStack
                .Where(other => other.Status == nameof(ReleaseStatus.CUT))
                .OrderByDescending(other => other.CutAt).ThenByDescending(other => other.Id)
                .Select(other => new InTesting(other.Id, other.Version))
                .ToList(),
            needs: needs.Pairs(),
            nextVersion: NextVersion.After(release.Version, ofTheStack.Select(other => other.Version)),
            targetingCount: checked((int)counts.Targeting),
            waiting: waiting
                .Select(issue => new Waiting(
                    issue.IssueKey, Enum.Parse<MergeWaitingReason>(issue.MergeWaiting!), issue.StackId, issue.Title))
                .ToList()));
    }

    private async Task<CutOutcome> ApplyAsync(Guid userId, ReleaseRow found, CutBody? body, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
            await db.ShareStackAsync(found.StackId, cancellationToken);
            await db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {found.Id} FOR UPDATE", cancellationToken);
            if (await db.ReleaseByIdAsync(found.Id, cancellationToken) is not { } release)
            {
                return new CutOutcome.Gone();
            }

            await db.Database.ExecuteSqlAsync(
                $"SELECT id FROM issue WHERE release_id = {release.Id} ORDER BY id FOR NO KEY UPDATE", cancellationToken);
            var listed = (await db.InReleaseIdsAsync(release, cancellationToken)).ToHashSet();
            var issues = await db.LiveIssues()
                .Where(issue => issue.ReleaseId == release.Id)
                .OrderBy(issue => issue.KeySeq)
                .ToListAsync(cancellationToken);
            var versions = await db.Set<ReleaseRow>().AsNoTracking()
                .Where(other => other.StackId == release.StackId)
                .Select(other => other.Version)
                .ToListAsync(cancellationToken);
            var decision = CutRules.Decide(
                Enum.Parse<ReleaseStatus>(release.Status),
                release.Version,
                issues.Where(issue => listed.Contains(issue.Id)).Select(issue => issue.IssueKey).ToList(),
                versions,
                body);
            if (decision is not CutDecision.Proceed proceed)
            {
                return new CutOutcome.Refused(decision);
            }

            var now = time.GetUtcNow();
            if (await FreezeAndOpenAsync(userId, release, proceed.NextVersion, body!.NextTargetDate, now, cancellationToken)
                is not { } next)
            {
                return new CutOutcome.Refused(new CutDecision.VersionTaken(proceed.NextVersion));
            }

            var held = issues.Where(issue => proceed.Held.Contains(issue.IssueKey)).Select(issue => issue.Id).ToHashSet();
            var moves = issues.ToLookup(
                issue => CutRules.MoveOf(issue.Id, issue.ParentId, issue.ReleaseIncludedAt is not null, held));
            foreach (var issue in moves[CutMove.HeldBack].Concat(moves[CutMove.MovesOn]))
            {
                issue.CarryTo(next.Id, userId, now);
            }

            var tested = moves[CutMove.Stays].Where(issue => listed.Contains(issue.Id)).ToList();
            await SplitAsync(userId, release, tested, now, cancellationToken);
            Record(userId, release, next, moves, now);
            await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            TrackerTelemetry.ReleasesCut.Add(1);
            LogCut(release.Id, release.ProjectId, tested.Count, moves[CutMove.HeldBack].Count(), moves[CutMove.MovesOn].Count(), next.Id);
            return new CutOutcome.Done(new CutResult(
                [],
                await reader.ReadAsync(release, cancellationToken), await releases.ViewOfAsync(next, cancellationToken)));
        }
        catch (DbUpdateConcurrencyException)
        {
            return new CutOutcome.Stale();
        }
    }

    /// <summary>Saved as <c>CUT</c> before the next is inserted: <c>uq_release_open_per_stack</c> is checked row by row.</summary>
    /// <returns>The new open release, or null when a rename took its version since the rules read the stack's.</returns>
    private async Task<ReleaseRow?> FreezeAndOpenAsync(
        Guid userId, ReleaseRow release, string version, DateOnly? targetDate, DateTimeOffset now, CancellationToken cancellationToken)
    {
        release.MarkCut(userId, now);
        await db.SaveChangesAsync(cancellationToken);
        var next = ReleaseRow.Create(
            ids.NewId(), CompanyId, release.ProjectId, release.StackId, version, null, targetDate, userId, now);
        db.Add(next);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: VersionIndex })
        {
            return null;
        }

        return next;
    }

    /// <summary>
    /// Splits each area of what goes to testing and gives every part its release area, owned by whoever owned the same area and
    /// part in the stack's previous cut and still works on the project.
    /// </summary>
    private async Task SplitAsync(
        Guid userId, ReleaseRow release, IReadOnlyList<IssueRow> tested, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var lists = SortingLists.Of(await classification.VocabularyAsync(release.ProjectId, cancellationToken));
        var limit = await limits.OfAsync(release.ProjectId, cancellationToken);
        var parentIds = tested.Select(issue => issue.ParentId).OfType<Guid>().Distinct().ToList();
        var parentNumbers = await db.Set<IssueRow>().AsNoTracking()
            .Where(issue => parentIds.Contains(issue.Id))
            .ToDictionaryAsync(issue => issue.Id, issue => issue.KeySeq, cancellationToken);
        var previous = await PreviousAreasAsync(release, cancellationToken);
        var works = new Dictionary<Guid, bool>();
        foreach (var area in tested.GroupBy(issue => lists.LiveArea(issue.AreaId)))
        {
            var parts = AreaSplit.Of(
                area.Select(issue => new SplitIssue(
                        issue.KeySeq,
                        lists.AudiencePosition(issue.AudienceId),
                        issue.ParentId is { } parent ? parentNumbers[parent] : null))
                    .ToList(),
                limit);
            foreach (var issue in area)
            {
                issue.GivePart(parts[issue.KeySeq], area.Key);
            }

            foreach (var part in parts.Values.Distinct().Order())
            {
                var owner = previous.GetValueOrDefault((area.Key, part));
                if (owner is { } person && !works.ContainsKey(person))
                {
                    works[person] = await access.CanDoAsync(person, release.ProjectId, Contribute, cancellationToken);
                }

                db.Add(ReleaseAreaRow.Create(
                    ids.NewId(), CompanyId, release.Id, area.Key, part, owner is { } kept && works[kept] ? kept : null, userId, now));
            }
        }
    }

    /// <summary>The owners of the stack's latest earlier cut or closed release, by area and part.</summary>
    private async Task<IReadOnlyDictionary<(Guid? AreaId, short Part), Guid?>> PreviousAreasAsync(
        ReleaseRow release, CancellationToken cancellationToken)
    {
        var previous = await db.Set<ReleaseRow>().AsNoTracking()
            .Where(other => other.StackId == release.StackId
                && other.Id != release.Id
                && other.Status != nameof(ReleaseStatus.OPEN))
            .OrderByDescending(other => other.CutAt).ThenByDescending(other => other.Id)
            .Select(other => (Guid?)other.Id)
            .FirstOrDefaultAsync(cancellationToken);
        return await db.Set<ReleaseAreaRow>().AsNoTracking()
            .Where(area => area.ReleaseId == previous)
            .ToDictionaryAsync(area => (area.AreaId, area.Part), area => area.OwnerId, cancellationToken);
    }

    /// <summary>Each issue's history says what the cut did to it; the audit trail records the cut.</summary>
    private void Record(Guid userId, ReleaseRow release, ReleaseRow next, ILookup<CutMove, IssueRow> moves, DateTimeOffset now)
    {
        foreach (var issue in moves[CutMove.Stays])
        {
            History(issue, "issue.release_cut", new JsonObject
            {
                ["key"] = issue.IssueKey,
                ["releaseId"] = release.Id,
                ["version"] = release.Version,
            });
        }

        foreach (var issue in moves[CutMove.HeldBack])
        {
            History(issue, "issue.release_held_back", new JsonObject
            {
                ["key"] = issue.IssueKey,
                ["releaseId"] = next.Id,
                ["version"] = next.Version,
                ["previousReleaseId"] = release.Id,
            });
        }

        foreach (var issue in moves[CutMove.MovesOn])
        {
            History(issue, "issue.release_targeted", new JsonObject
            {
                ["key"] = issue.IssueKey,
                ["releaseId"] = next.Id,
                ["version"] = next.Version,
                ["previousReleaseId"] = release.Id,
            });
        }

        audit.Record(
            release.ProjectId,
            userId,
            "release.cut",
            "release",
            release.Id,
            new JsonObject
            {
                ["stackId"] = release.StackId,
                ["version"] = release.Version,
                ["nextReleaseId"] = next.Id,
                ["nextVersion"] = next.Version,
                ["heldBack"] = moves[CutMove.HeldBack].Count(),
                ["movedOn"] = moves[CutMove.MovesOn].Count(),
            },
            now);

        void History(IssueRow issue, string action, JsonObject changes) =>
            audit.Record(release.ProjectId, userId, action, "issue", issue.Id, changes, now);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Release {ReleaseId} of project {ProjectId} cut: {Tested} to testing, {HeldBack} held back, {MovedOn} moved on; next release {NextReleaseId}")]
    private partial void LogCut(Guid releaseId, Guid projectId, int tested, int heldBack, int movedOn, Guid nextReleaseId);
}
