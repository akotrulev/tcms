using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tracker.Sorting;

/// <summary>
/// After a sorting run ends <c>DONE</c>, asks for another while issues of the project still wait (plan 040). A repeated delivery
/// asks twice, and the queue keeps one open job.
/// </summary>
internal sealed partial class SortingContinuation(TcmsDbContext db, IOutbox outbox, ILogger<SortingContinuation> logger)
    : IOutboxHandler<SortingSignal>
{
    public async Task HandleAsync(OutboxMessage message, SortingSignal payload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (!await db.WaitingIssues(payload.ProjectId).AnyAsync(cancellationToken))
        {
            return;
        }

        SortRequest.Announce(outbox, payload.ProjectId);
        await db.SaveChangesAsync(cancellationToken);
        LogStillWaiting(payload.ProjectId);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Issues of project {ProjectId} still wait after a sorting run; another is asked for.")]
    private partial void LogStillWaiting(Guid projectId);
}
