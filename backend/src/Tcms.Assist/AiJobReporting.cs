using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Assist.Persistence;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using AgentRow = Tcms.Assist.Persistence.ServerAgent;
using AiJobRow = Tcms.Assist.Persistence.AiJob;

namespace Tcms.Assist;

/// <summary>Applies a run's report to its job, in the company the lease names.</summary>
internal sealed partial class AiJobReporting(
    TcmsDbContext db,
    AiJobKinds kinds,
    IOptions<AssistOptions> options,
    TimeProvider time,
    ILogger<AiJobReporting> logger)
{
    public async Task<AiReportOutcome> ApplyAsync(Guid leaseId, AiRunReport report, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await LockLeasedAsync(leaseId, cancellationToken) is not { } job)
        {
            return AiReportOutcome.UnknownLease;
        }

        var now = time.GetUtcNow();
        var cancelled = job.Status == AiJobStatus.Cancelled;
        if (!cancelled && (job.Status != AiJobStatus.Running || job.LeaseUntil <= now.UtcDateTime))
        {
            return AiReportOutcome.UnknownLease;
        }

        job.Spend(ProviderOf(job, report.Model), report.Model, report.InputTokens, report.OutputTokens);
        if (!cancelled)
        {
            await EndRunAsync(job, report, now, cancellationToken);
        }

        await db.DropLeaseAsync(job.Id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        Count(job, report, cancelled);
        return cancelled ? AiReportOutcome.Cancelled : AiReportOutcome.Recorded;
    }

    /// <summary>The leased job under a row lock. The lease is read again after it: a report that held the lock drops it.</summary>
    private async Task<AiJobRow?> LockLeasedAsync(Guid leaseId, CancellationToken cancellationToken)
    {
        var locked = await db.Database
            .SqlQuery<Guid>(
                $"""
                 SELECT j.id AS "Value" FROM ai_job j JOIN ai_job_lease l ON l.job_id = j.id
                  WHERE l.lease_id = {leaseId} FOR UPDATE OF j
                 """)
            .ToListAsync(cancellationToken);
        return locked.Count == 0 || !await db.Set<AiJobLease>().AnyAsync(lease => lease.LeaseId == leaseId, cancellationToken)
            ? null
            : await db.Set<AiJobRow>().SingleAsync(job => job.Id == locked[0], cancellationToken);
    }

    /// <summary>A person's run is claimed without a provider, so it is read off the instance's model list.</summary>
    private string? ProviderOf(AiJobRow job, string model) =>
        job.Provider ?? options.Value.Models.FirstOrDefault(entry => entry.Id == model)?.Provider;

    private async Task EndRunAsync(AiJobRow job, AiRunReport report, DateTimeOffset now, CancellationToken cancellationToken)
    {
        switch (report.Outcome)
        {
            case AiJobResultOutcome.DONE:
                job.Succeed(report.Summary, now);
                break;
            case AiJobResultOutcome.FAILED:
                job.Fail(report.ErrorCode, report.Summary, now);
                break;
            case AiJobResultOutcome.RETRY:
                job.Retry(report.ErrorCode, report.Summary, now);
                break;
            case AiJobResultOutcome.KEY_REFUSED:
                await RefuseKeyAsync(job, report.ErrorCode ?? AiJobRules.KeyRejected, now, cancellationToken);
                break;
            default:
                throw new InvalidOperationException($"Unmapped outcome {report.Outcome}.");
        }

        if (job.Status is AiJobStatus.Done or AiJobStatus.Failed)
        {
            await kinds.EndedAsync(job, cancellationToken);
        }
    }

    /// <summary>A person's refused key is theirs to fix: only a server-agent run marks the agent.</summary>
    private async Task RefuseKeyAsync(AiJobRow job, string code, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var startedAt = job.StartedAt ?? now.UtcDateTime;
        job.ReturnForRefusedKey(code, now);
        if (job.Payer != AiJobPayers.ServerAgent)
        {
            return;
        }

        await db.LockServerAgentAsync(job.ProjectId, cancellationToken);
        var agent = await db.Set<AgentRow>().SingleOrDefaultAsync(row => row.ProjectId == job.ProjectId, cancellationToken);
        if (agent?.RefuseKey(code, startedAt, now) is true)
        {
            LogKeyRefused(logger, job.ProjectId);
        }
    }

    private void Count(AiJobRow job, AiRunReport report, bool cancelled)
    {
        var outcome = cancelled ? "cancelled" : report.Outcome.ToString().ToLowerInvariant();
        AssistTelemetry.Job(outcome, job.Payer);
        AssistTelemetry.RunTokens(report.InputTokens + report.OutputTokens, job.Payer);
        LogReported(logger, job.Id, outcome, job.Status);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "AI job {JobId} reported {Outcome}; it is now {Status}")]
    private static partial void LogReported(ILogger logger, Guid jobId, string outcome, string status);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "The vendor refused the server agent key of project {ProjectId}; its jobs wait until a key is saved again")]
    private static partial void LogKeyRefused(ILogger logger, Guid projectId);
}
