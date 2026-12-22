using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Assist.Persistence;
using Tcms.Identity;
using Tcms.Tenancy.Persistence;
using AiJobRow = Tcms.Assist.Persistence.AiJob;

namespace Tcms.Assist;

/// <summary>
/// What a Member does to a job: cancel, retry, or claim it to run on their own key. The endpoints have asked the permission.
/// </summary>
internal sealed partial class AiJobService(
    TcmsDbContext db,
    AiJobKinds kinds,
    AiJobReader reader,
    AiJobRuns runs,
    IAiTokens tokens,
    TimeProvider time,
    ILogger<AiJobService> logger)
{
    private const string DedupeIndex = "ai_job_dedupe_idx";

    public Task<AiJobWrite> CancelAsync(Guid userId, Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        ChangeAsync(userId, projectId, jobId, "cancelled", (job, now) => job.Cancel(now), cancellationToken);

    public Task<AiJobWrite> RetryAsync(Guid userId, Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        ChangeAsync(userId, projectId, jobId, "reopened", (job, now) => job.Reopen(now), cancellationToken);

    public async Task<AiJobWrite> ClaimAsync(Guid userId, Guid projectId, Guid jobId, CancellationToken cancellationToken)
    {
        using var activity = AssistTelemetry.Source.StartActivity(AssistTelemetry.ClaimSpan);
        var tokenId = await tokens.InAppAsync(userId, projectId, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await db.LockAsync(projectId, jobId, cancellationToken) is not { } job)
        {
            return new AiJobWrite.Missing();
        }

        var now = time.GetUtcNow();
        await db.AbandonIfExpiredAsync(job, kinds, now, cancellationToken);
        if (job.Status != AiJobStatus.Pending || kinds.Find(job.Kind) is not { } kind)
        {
            return await RefuseAsync(transaction, cancellationToken);
        }

        job.Claim(userId, null, null, now);
        var run = await runs.OpenAsync(job, kind, userId, tokenId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        AssistTelemetry.Job("claimed", job.Payer);
        LogClaimed(logger, job.Id, userId);
        return new AiJobWrite.Claimed(run);
    }

    private async Task<AiJobWrite> ChangeAsync(
        Guid userId, Guid projectId, Guid jobId, string change, Func<AiJobRow, DateTimeOffset, bool> apply,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await db.LockAsync(projectId, jobId, cancellationToken) is not { } job)
        {
            return new AiJobWrite.Missing();
        }

        var now = time.GetUtcNow();
        await db.AbandonIfExpiredAsync(job, kinds, now, cancellationToken);
        if (!apply(job, now))
        {
            return await RefuseAsync(transaction, cancellationToken);
        }

        if (job.Status == AiJobStatus.Cancelled)
        {
            await kinds.EndedAsync(job, cancellationToken);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsOpenDuplicate(exception))
        {
            return new AiJobWrite.Refused();
        }

        await transaction.CommitAsync(cancellationToken);
        if (job.Status == AiJobStatus.Cancelled)
        {
            AssistTelemetry.Job("cancelled", job.Payer);
        }

        LogChanged(logger, job.Id, change, userId);
        return new AiJobWrite.Written(await reader.ViewOfAsync(job, cancellationToken));
    }

    /// <summary>Refuses the write, keeping the end of an abandoned run found on the way.</summary>
    private async Task<AiJobWrite> RefuseAsync(IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new AiJobWrite.Refused();
    }

    /// <summary>Another open job already holds this one's dedupe key, so it cannot be opened again beside it.</summary>
    private static bool IsOpenDuplicate(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: DedupeIndex };

    [LoggerMessage(Level = LogLevel.Information, Message = "AI job {JobId} claimed by user {UserId} to run on their own key")]
    private static partial void LogClaimed(ILogger logger, Guid jobId, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "AI job {JobId} {Change} by user {UserId}")]
    private static partial void LogChanged(ILogger logger, Guid jobId, string change, Guid userId);
}
