using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ReleasePackEntryRow = Tcms.Tracker.Persistence.ReleasePackEntry;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>
/// The one way a cut release's sheets are asked for and no longer asked for (plan 044 §2): each request is an outbox event in the
/// transaction of what caused it, which <c>Tcms.Assist</c> turns into jobs. Ungated: the caller has passed its gate.
/// </summary>
internal sealed partial class PackWriteRequests(
    TcmsDbContext db, ReleaseContentsReader reader, IOutbox outbox, TimeProvider time, ILogger<PackWriteRequests> logger)
{
    /// <summary>Records the request in the caller's unit of work; nothing for no parts.</summary>
    /// <param name="requestedBy">The person who asked, or null when the product did.</param>
    /// <param name="unattended">Whether the project's server agent may run it: false spends the asker's own key.</param>
    public static void Announce(
        IOutbox outbox,
        Guid projectId,
        Guid releaseId,
        IReadOnlyList<PackWritePart> parts,
        Guid? requestedBy,
        bool unattended)
    {
        ArgumentNullException.ThrowIfNull(outbox);
        ArgumentNullException.ThrowIfNull(parts);
        if (parts.Count > 0)
        {
            outbox.Record(
                PackWriteRequested.Aggregate, releaseId, OutboxEvents.PackWriteRequested,
                new PackWriteRequested(projectId, releaseId, parts, requestedBy, unattended));
        }
    }

    /// <summary>Records, in the caller's unit of work, that the release's waiting writing jobs have nothing left to do.</summary>
    public static void Cancel(IOutbox outbox, Guid releaseId)
    {
        ArgumentNullException.ThrowIfNull(outbox);
        outbox.Record(
            PackWriteRequested.Aggregate, releaseId, OutboxEvents.PackWriteCancelled, new PackWriteCancelled(releaseId));
    }

    /// <summary>
    /// A person's request on a <c>CUT</c> release whose row the caller holds: marks the entries it names and asks, on their own
    /// account, for the parts that have one missing or marked. Saves.
    /// </summary>
    public async Task<PackOutcome> AskAsync(
        Guid userId, ReleaseRow release, PackWriteAsk ask, CancellationToken cancellationToken)
    {
        var contents = await reader.ReadAsync(release, cancellationToken);
        if (ask.Part is { } named && PackPart.Of(contents, named.AreaId, named.Part) is null)
        {
            return new PackOutcome.NotFound();
        }

        if (!ask.Keys.IsSubsetOf(contents.Issues.Select(issue => issue.Key)))
        {
            return new PackOutcome.NotAReleaseIssue();
        }

        var rows = await db.PackIssueRowsAsync(release, contents.Issues, cancellationToken);
        var entries = await db.Set<ReleasePackEntryRow>()
            .Where(entry => entry.ReleaseId == release.Id)
            .ToDictionaryAsync(entry => entry.IssueId, cancellationToken);
        var now = time.GetUtcNow();
        var toWrite = new HashSet<string>(StringComparer.Ordinal);
        foreach (var issue in contents.Issues)
        {
            var entry = entries.GetValueOrDefault(rows[issue.Key].Id);
            if (entry is not null && PackWriteRules.Marks(ask, issue, entry.EditedById is not null))
            {
                entry.AskRedraft(now);
            }

            if (PackRules.ShouldWrite(entry is not null, entry?.RedraftRequestedAt is not null))
            {
                toWrite.Add(issue.Key);
            }
        }

        var parts = PackWriteRules.PartsToWrite(contents, toWrite, ask.Part);
        Announce(outbox, release.ProjectId, release.Id, parts, userId, unattended: false);
        await db.SaveChangesAsync(cancellationToken);
        return new PackOutcome.Asked(new PackWriteResult(parts.Select(part => new Parts(part.AreaId, part.Part)).ToList()));
    }

    /// <summary>
    /// Issues that have just arrived in a part of the release: the parts of those with no entry are asked for, unattended. An
    /// entry follows its issue, so one that has it asks for nothing. The caller saves.
    /// </summary>
    /// <param name="contents">The release as read after the issues arrived.</param>
    public async Task ArrivedAsync(
        ReleaseRow release,
        ReleaseContents contents,
        IReadOnlyCollection<IssueRow> arrived,
        CancellationToken cancellationToken)
    {
        var ids = arrived.Select(issue => issue.Id).ToList();
        var written = (await db.Set<ReleasePackEntryRow>().AsNoTracking()
                .Where(entry => entry.ReleaseId == release.Id && ids.Contains(entry.IssueId))
                .Select(entry => entry.IssueId)
                .ToListAsync(cancellationToken))
            .ToHashSet();
        var missing = arrived.Where(issue => !written.Contains(issue.Id))
            .Select(issue => issue.IssueKey)
            .ToHashSet(StringComparer.Ordinal);
        var parts = PackWriteRules.PartsToWrite(contents, missing, only: null);
        Announce(outbox, release.ProjectId, release.Id, parts, requestedBy: null, unattended: true);
    }

    /// <summary>
    /// <see cref="ArrivedAsync"/> for issues given another area: those in a cut release moved into a part of it. Call after the
    /// change is saved, in its transaction; the caller saves again.
    /// </summary>
    public async Task AreaChangedAsync(IReadOnlyCollection<IssueRow> issues, CancellationToken cancellationToken)
    {
        var included = issues.Where(issue => issue.ReleaseId is not null && issue.ReleaseIncludedAt is not null)
            .ToLookup(issue => issue.ReleaseId.GetValueOrDefault());
        if (included.Count == 0)
        {
            return;
        }

        var releaseIds = included.Select(group => group.Key).ToList();
        var cut = await db.Set<ReleaseRow>().AsNoTracking()
            .Where(release => releaseIds.Contains(release.Id) && release.Status == nameof(ReleaseStatus.CUT))
            .ToListAsync(cancellationToken);
        foreach (var release in cut)
        {
            var contents = await reader.ReadAsync(release, cancellationToken);
            await ArrivedAsync(release, contents, included[release.Id].ToList(), cancellationToken);
        }
    }

    /// <summary>
    /// Called before a move that enters the <c>DONE</c> role writes the issue. When the issue is failed in the cut release it
    /// is in, takes the release's lock, which a save of an entry waits for, so the mark <see cref="FixRejoinedAsync"/> makes is
    /// not written over. The release first and the issue after it is the order a close locks in.
    /// </summary>
    /// <returns>The release whose failed issue this is; null when the move is no fix.</returns>
    public async Task<Guid?> HoldFailedReleaseAsync(IssueRow issue, CancellationToken cancellationToken)
    {
        if (issue.ReleaseId is not { } releaseId
            || await db.VerdictsOf(releaseId, issue.Id).FirstOrDefaultAsync(cancellationToken)
                is not { Outcome: TestVerdictResult.FAIL })
        {
            return null;
        }

        await db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {releaseId} FOR NO KEY UPDATE", cancellationToken);
        return await db.Set<ReleaseRow>().AsNoTracking()
            .AnyAsync(release => release.Id == releaseId && release.Status == nameof(ReleaseStatus.CUT), cancellationToken)
                ? releaseId
                : null;
    }

    /// <summary>
    /// The locks of <see cref="HoldFailedReleaseAsync"/> for a caller that locks its issues before it knows which it moves: the
    /// cut releases those issues are in, taken before the issues.
    /// </summary>
    public Task HoldCutReleasesAsync(Guid[] issueIds, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
             SELECT id FROM release
              WHERE status = 'CUT' AND id IN (SELECT release_id FROM issue WHERE id = ANY({issueIds}))
              ORDER BY id FOR NO KEY UPDATE
             """,
            cancellationToken);

    /// <summary>
    /// A failed issue's fix reached <c>DONE</c>: its entry is marked for redraft unless a person holds it, and its part is asked
    /// for, unattended, while the part has something to write. Saves.
    /// </summary>
    public async Task FixRejoinedAsync(Guid releaseId, IssueRow issue, CancellationToken cancellationToken)
    {
        var release = await db.Set<ReleaseRow>().AsNoTracking()
            .SingleAsync(row => row.Id == releaseId, cancellationToken);
        var entry = await db.Set<ReleasePackEntryRow>()
            .SingleOrDefaultAsync(row => row.ReleaseId == releaseId && row.IssueId == issue.Id, cancellationToken);
        if (entry is { EditedById: null })
        {
            entry.AskRedraft(time.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
        }

        var contents = await reader.ReadAsync(release, cancellationToken);
        if (contents.Issues.SingleOrDefault(row => row.Key == issue.IssueKey) is not { } listed
            || PackPart.Of(contents, listed.AreaId, listed.Part) is not { } part)
        {
            return;
        }

        var rows = await db.PackIssueRowsAsync(release, part.Issues, cancellationToken);
        var entries = await db.PackEntriesAsync(releaseId, rows.Values, cancellationToken);
        var toWrite = rows.Values
            .Where(row => PackRules.ShouldWrite(
                entries.ContainsKey(row.Id), entries.GetValueOrDefault(row.Id)?.RedraftRequestedAt is not null))
            .Select(row => row.IssueKey)
            .ToHashSet(StringComparer.Ordinal);
        var asked = PackWriteRules.PartsToWrite(contents, toWrite, new PackWritePart(listed.AreaId, listed.Part));
        Announce(outbox, release.ProjectId, releaseId, asked, requestedBy: null, unattended: true);
        await db.SaveChangesAsync(cancellationToken);
        LogRejoined(issue.Id, releaseId, release.ProjectId, entry?.EditedById is not null);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "The fix of failed issue {IssueId} rejoined release {ReleaseId} of project {ProjectId}; its entry is held {Held}")]
    private partial void LogRejoined(Guid issueId, Guid releaseId, Guid projectId, bool held);
}
