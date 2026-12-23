using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>
/// After a writing run ends <c>DONE</c>, asks for another of its part while the run wrote an entry and some are still missing or
/// marked (plan 044 §2), as the ended one was asked. A repeated delivery asks twice, and the queue keeps one open job.
/// </summary>
internal sealed partial class PackWriteContinuation(
    TcmsDbContext db, PackReader reader, IOutbox outbox, ILogger<PackWriteContinuation> logger)
    : IOutboxHandler<PackJobFinished>
{
    public async Task HandleAsync(OutboxMessage message, PackJobFinished payload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (await db.Set<ReleaseRow>().AsNoTracking()
                .SingleOrDefaultAsync(
                    row => row.Id == payload.ReleaseId && row.Status == nameof(ReleaseStatus.CUT), cancellationToken)
                is not { } release
            || await reader.PartAsync(release, payload.AreaId, payload.Part, cancellationToken) is not { } part)
        {
            return;
        }

        var rows = await db.PackIssueRowsAsync(release, part.Issues, cancellationToken);
        var entries = await db.PackEntriesAsync(release.Id, rows.Values, cancellationToken);
        if (!PackWriteRules.AsksAgain(
                rows.Values.Select(issue => entries.GetValueOrDefault(issue.Id)).ToList(), payload.StartedAt.UtcDateTime))
        {
            return;
        }

        PackWriteRequests.Announce(
            outbox, release.ProjectId, release.Id, [new PackWritePart(payload.AreaId, payload.Part)], payload.RequestedBy,
            payload.Unattended);
        await db.SaveChangesAsync(cancellationToken);
        LogMore(payload.Part, release.Id, release.ProjectId);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Entries of part {Part} of release {ReleaseId} of project {ProjectId} still wait after a run; another is asked for.")]
    private partial void LogMore(int part, Guid releaseId, Guid projectId);
}
