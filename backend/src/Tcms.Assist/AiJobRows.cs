using Microsoft.EntityFrameworkCore;
using Tcms.Assist.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Assist;

/// <summary>Jobs read under a row lock, for a write. Call inside a transaction, in the company's scope.</summary>
internal static class AiJobRows
{
    /// <summary>The project's job, locked until the transaction ends; null when the project has none such.</summary>
    public static async Task<AiJob?> LockAsync(
        this TcmsDbContext db, Guid projectId, Guid jobId, CancellationToken cancellationToken)
    {
        var locked = await db.Database
            .SqlQuery<Guid>($"""SELECT id AS "Value" FROM ai_job WHERE id = {jobId} AND project_id = {projectId} FOR UPDATE""")
            .ToListAsync(cancellationToken);
        return locked.Count == 0 ? null : await db.Set<AiJob>().SingleAsync(job => job.Id == jobId, cancellationToken);
    }

    /// <summary>Ends a locked job's run if its lease has passed, dropping the lease.</summary>
    public static async Task AbandonIfExpiredAsync(
        this TcmsDbContext db, AiJob job, AiJobKinds kinds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var payer = job.Payer;
        if (!job.Abandon(now))
        {
            return;
        }

        await db.DropLeaseAsync(job.Id, cancellationToken);
        AssistTelemetry.Job("expired", payer);
        if (job.Status == AiJobStatus.Failed)
        {
            await kinds.EndedAsync(job, cancellationToken);
        }
    }

    public static Task DropLeaseAsync(this TcmsDbContext db, Guid jobId, CancellationToken cancellationToken) =>
        db.Set<AiJobLease>().Where(lease => lease.JobId == jobId).ExecuteDeleteAsync(cancellationToken);
}
