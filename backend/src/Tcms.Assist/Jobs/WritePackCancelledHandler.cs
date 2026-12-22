using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Assist.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Assist.Jobs;

/// <summary>
/// Cancels a closed release's writing jobs that are still waiting. A running one is left: its writes are refused. A repeated
/// delivery finds none.
/// </summary>
internal sealed partial class WritePackCancelledHandler(
    TcmsDbContext db, AiJobKinds kinds, TimeProvider time, ILogger<WritePackCancelledHandler> logger)
    : IOutboxHandler<PackWriteCancelled>
{
    public async Task HandleAsync(OutboxMessage message, PackWriteCancelled payload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payload);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var locked = await db.Database
            .SqlQuery<Guid>(
                $"""
                 SELECT id AS "Value" FROM ai_job
                  WHERE kind = {WritePackJob.KindName} AND subject_id = {payload.ReleaseId} AND status = 'PENDING' FOR UPDATE
                 """)
            .ToListAsync(cancellationToken);
        var waiting = await db.Set<AiJob>().Where(job => locked.Contains(job.Id)).ToListAsync(cancellationToken);
        var now = time.GetUtcNow();
        foreach (var job in waiting)
        {
            job.Cancel(now);
            await kinds.EndedAsync(job, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        foreach (var job in waiting)
        {
            AssistTelemetry.Job("cancelled", job.Payer);
        }

        LogCancelled(waiting.Count, payload.ReleaseId);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Cancelled {Jobs} waiting writing job(s) of closed release {ReleaseId}.")]
    private partial void LogCancelled(int jobs, Guid releaseId);
}
