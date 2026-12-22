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
using Tcms.Tracker.Releases.Packs;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ReleaseAreaRow = Tcms.Tracker.Persistence.ReleaseArea;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The cut of a stack's open release (plan 041 §2): its preview, the one transaction that freezes it and opens the next, alone or
/// with other stacks' releases (plan 042), and the read of a release's contents. The preview and the cut cost <c>release:cut</c>, the contents <c>project:contribute</c>.
/// </summary>
/// <remarks>
/// The cut locks in this order: the stacks (share, so an archive, which takes one for update, cannot interleave), the release rows
/// for update in id order, then their issues.
/// </remarks>
internal sealed partial class ReleaseCutService(
    TcmsDbContext db,
    ProjectScope scope,
    ReleaseService releases,
    ReleaseContentsReader reader,
    IssueNeedReader needReader,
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

    /// <summary>A release whose own checks passed, and what the cut was judged on.</summary>
    /// <param name="Name">Its stack and version, as a refusal names it.</param>
    private sealed record Checked(
        ReleaseRow Release,
        string Name,
        IReadOnlyList<IssueRow> Issues,
        IReadOnlySet<Guid> Listed,
        IReadOnlySet<Guid> Held,
        string NextVersion,
        DateOnly? NextTargetDate);

    /// <summary>One release as the transaction cut it, for what is counted and read once it has committed.</summary>
    private sealed record Written(ReleaseRow Release, ReleaseRow Next, int Tested, int HeldBack, int MovedOn, int CutWithout);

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
        activity?.SetTag(TrackerTelemetry.ReleasesTag, 1 + (body?.Also?.Count ?? 0));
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
            return new CutOutcome.Refused(new CutDecision.NotOpen(), null);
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

    /// <summary>
    /// The cut of one release, or of several in one transaction (plan 042 §2): every release's checks and then the needs across
    /// them run before anything is written, so a refusal from any of them cuts nothing.
    /// </summary>
    private async Task<CutOutcome> ApplyAsync(Guid userId, ReleaseRow found, CutBody? body, CancellationToken cancellationToken)
    {
        var (choices, invalid) = CutRules.ChoicesOf(found.Id, body);
        if (invalid is not null)
        {
            return new CutOutcome.Refused(invalid, null);
        }

        var ids = choices.Select(choice => choice.ReleaseId).ToList();
        var named = await db.Set<ReleaseRow>().AsNoTracking()
            .Where(release => ids.Contains(release.Id) && release.ProjectId == found.ProjectId)
            .ToListAsync(cancellationToken);
        if (named.Count != ids.Count)
        {
            return new CutOutcome.Gone();
        }

        try
        {
            await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
            if (await LockAsync(named, cancellationToken) is not { } locked)
            {
                return new CutOutcome.Gone();
            }

            var stackIds = named.Select(release => release.StackId).ToList();
            var stackNames = await db.Set<StackRow>().AsNoTracking()
                .Where(stack => stackIds.Contains(stack.Id))
                .ToDictionaryAsync(stack => stack.Id, stack => stack.Name, cancellationToken);
            var checkedReleases = new List<Checked>(choices.Count);
            foreach (var choice in choices)
            {
                var release = locked[choice.ReleaseId];
                var name = $"{stackNames[release.StackId]} {release.Version}";
                var (decision, issues, listed) = await CheckAsync(release, choice.Body, cancellationToken);
                if (decision is not CutDecision.Proceed proceed)
                {
                    return new CutOutcome.Refused(CutRules.Under(choice.Field, decision), name);
                }

                var held = issues.Where(issue => proceed.Held.Contains(issue.IssueKey)).Select(issue => issue.Id).ToHashSet();
                checkedReleases.Add(new Checked(
                    release, name, issues, listed, held, proceed.NextVersion, choice.Body?.NextTargetDate));
            }

            var unmet = await UnmetAsync(checkedReleases, cancellationToken);
            var unacknowledged = CutRules.Unacknowledged(unmet.Select(need => need.Pair).ToList(), body?.AcknowledgedNeeds);
            if (unacknowledged.Count > 0)
            {
                return new CutOutcome.Refused(new CutDecision.NeedsUnmet(unacknowledged), null);
            }

            var now = time.GetUtcNow();
            var cuts = new List<Written>(checkedReleases.Count);
            foreach (var one in checkedReleases)
            {
                var own = one.Issues.Select(issue => issue.Id).ToHashSet();
                var without = unmet.Where(need => own.Contains(need.NeedingId)).Select(need => need.Pair).ToList();
                if (await WriteAsync(userId, one, without, now, cancellationToken) is not { } written)
                {
                    return new CutOutcome.Refused(new CutDecision.VersionTaken(one.NextVersion), one.Name);
                }

                cuts.Add(written);
            }

            await outbox.RecordCoalescedAsync(OutboxEvents.IssuesChanged, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            cuts.ForEach(Count);
            var views = new List<Also>(cuts.Count);
            foreach (var cut in cuts)
            {
                views.Add(new Also(
                    await reader.ReadAsync(cut.Release, cancellationToken),
                    await releases.ViewOfAsync(cut.Next, cancellationToken)));
            }

            return new CutOutcome.Done(new CutResult(views.Skip(1).ToList(), views[0].Contents, views[0].Next));
        }
        catch (DbUpdateConcurrencyException)
        {
            return new CutOutcome.Stale();
        }
    }

    /// <summary>
    /// Every stack share-locked, then every release row locked for update, then their issues, each in id order so two cuts over
    /// some of the same releases take turns whatever order they name them in.
    /// </summary>
    /// <returns>The releases read again, tracked, by id; null when one was deleted before it could be locked.</returns>
    private async Task<IReadOnlyDictionary<Guid, ReleaseRow>?> LockAsync(
        IReadOnlyList<ReleaseRow> named, CancellationToken cancellationToken)
    {
        foreach (var stackId in named.Select(release => release.StackId).Distinct().Order())
        {
            await db.ShareStackAsync(stackId, cancellationToken);
        }

        var ids = named.Select(release => release.Id).Order().ToArray();
        foreach (var id in ids)
        {
            await db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {id} FOR UPDATE", cancellationToken);
        }

        var locked = await db.Set<ReleaseRow>()
            .Where(release => ids.Contains(release.Id))
            .ToDictionaryAsync(release => release.Id, cancellationToken);
        if (locked.Count != ids.Length)
        {
            return null;
        }

        await db.Database.ExecuteSqlAsync(
            $"SELECT id FROM issue WHERE release_id = ANY({ids}) ORDER BY id FOR NO KEY UPDATE", cancellationToken);
        return locked;
    }

    /// <summary>One locked release against the rules of a cut, with the issues they were judged on.</summary>
    private async Task<(CutDecision Decision, IReadOnlyList<IssueRow> Issues, IReadOnlySet<Guid> Listed)> CheckAsync(
        ReleaseRow release, CutBody? body, CancellationToken cancellationToken)
    {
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
        return (decision, issues, listed);
    }

    /// <summary>
    /// The needs these releases would go without, each with the id of its needing issue. Read before any release is marked
    /// <c>CUT</c>, or a needed issue left behind would read as already in testing.
    /// </summary>
    private async Task<IReadOnlyList<(Guid NeedingId, NeedPair Pair)>> UnmetAsync(
        IReadOnlyList<Checked> checkedReleases, CancellationToken cancellationToken)
    {
        var needs = await needReader.ReadAsync(
            checkedReleases.SelectMany(one => one.Issues).Select(issue => issue.Id).ToList(), cancellationToken);
        var cutting = checkedReleases.Select(one => one.Release.Id).ToHashSet();
        var held = checkedReleases.SelectMany(one => one.Held).ToHashSet();
        return needs.Links
            .Where(link => NeedCheck.Unmet(link.Needing.Side, link.Needed.Side, cutting, held))
            .Select(link => (link.Needing.Issue.Id, new NeedPair(link.Needing.Issue.IssueKey, link.Needed.Issue.IssueKey)))
            .ToList();
    }

    /// <summary>Freezes one checked release, opens the next, moves what stays behind and splits the rest into areas.</summary>
    /// <returns>Null when a rename took the next version since the rules read the stack's.</returns>
    private async Task<Written?> WriteAsync(
        Guid userId, Checked one, IReadOnlyList<NeedPair> without, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await FreezeAndOpenAsync(userId, one.Release, one.NextVersion, one.NextTargetDate, now, cancellationToken)
            is not { } next)
        {
            return null;
        }

        var moves = one.Issues.ToLookup(
            issue => CutRules.MoveOf(issue.Id, issue.ParentId, issue.ReleaseIncludedAt is not null, one.Held));
        foreach (var issue in moves[CutMove.HeldBack].Concat(moves[CutMove.MovesOn]))
        {
            issue.CarryTo(next.Id, userId, now);
        }

        var tested = moves[CutMove.Stays].Where(issue => one.Listed.Contains(issue.Id)).ToList();
        var parts = await SplitAsync(userId, one.Release, tested, now, cancellationToken);
        PackWriteRequests.Announce(outbox, one.Release.ProjectId, one.Release.Id, parts, userId, unattended: true);
        Record(userId, one.Release, next, moves, without, now);
        return new Written(
            one.Release, next, tested.Count, moves[CutMove.HeldBack].Count(), moves[CutMove.MovesOn].Count(), without.Count);
    }

    private void Count(Written cut)
    {
        TrackerTelemetry.ReleasesCut.Add(1);
        if (cut.CutWithout > 0)
        {
            TrackerTelemetry.ReleasesCutWithoutNeeds.Add(1);
        }

        LogCut(cut.Release.Id, cut.Release.ProjectId, cut.Tested, cut.HeldBack, cut.MovedOn, cut.CutWithout, cut.Next.Id);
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
    /// <returns>Every part that has issues, whose sheets the cut asks for.</returns>
    private async Task<IReadOnlyList<PackWritePart>> SplitAsync(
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
        var split = new List<PackWritePart>();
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
                split.Add(new PackWritePart(area.Key, part));
            }
        }

        return split;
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
    private void Record(
        Guid userId,
        ReleaseRow release,
        ReleaseRow next,
        ILookup<CutMove, IssueRow> moves,
        IReadOnlyList<NeedPair> without,
        DateTimeOffset now)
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
                ["cutWithoutNeeds"] = new JsonArray(without
                    .Select(JsonNode (pair) => new JsonObject { ["key"] = pair.Key, ["needsKey"] = pair.NeedsKey })
                    .ToArray()),
            },
            now);

        void History(IssueRow issue, string action, JsonObject changes) =>
            audit.Record(release.ProjectId, userId, action, "issue", issue.Id, changes, now);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Release {ReleaseId} of project {ProjectId} cut: {Tested} to testing, {HeldBack} held back, {MovedOn} moved on, {CutWithoutNeeds} unmet needs; next release {NextReleaseId}")]
    private partial void LogCut(
        Guid releaseId, Guid projectId, int tested, int heldBack, int movedOn, int cutWithoutNeeds, Guid nextReleaseId);
}
