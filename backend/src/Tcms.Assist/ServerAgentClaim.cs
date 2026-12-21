using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Assist.Persistence;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Tenancy.Persistence;
using AgentRow = Tcms.Assist.Persistence.ServerAgent;
using AiJobRow = Tcms.Assist.Persistence.AiJob;

namespace Tcms.Assist;

/// <summary>One company's part of the gateway's claim: the oldest job its server agents may run now, if any.</summary>
internal sealed partial class ServerAgentClaim(
    TcmsDbContext db,
    AiJobKinds kinds,
    AiJobRuns runs,
    ServerAgentKeys keys,
    IAiTokens tokens,
    TimeProvider time,
    ILogger<ServerAgentClaim> logger)
{
    public async Task<AiJobClaimed?> TryAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = time.GetUtcNow();
        await SweepAbandonedAsync(now, cancellationToken);
        var claimed = await ClaimOldestAsync(now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return claimed;
    }

    private async Task SweepAbandonedAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var expired = await db.Database
            .SqlQuery<Guid>(
                $"""SELECT id AS "Value" FROM ai_job WHERE status = 'RUNNING' AND lease_until <= {now} FOR UPDATE SKIP LOCKED""")
            .ToListAsync(cancellationToken);
        if (expired.Count == 0)
        {
            return;
        }

        foreach (var job in await db.Set<AiJobRow>().Where(row => expired.Contains(row.Id)).ToListAsync(cancellationToken))
        {
            await db.AbandonIfExpiredAsync(job, kinds, now, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A key this instance can no longer open is held as refused, and the next project's job is tried.</summary>
    private async Task<AiJobClaimed?> ClaimOldestAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        while (await LockOldestAsync(now, cancellationToken) is { } job)
        {
            var agent = await db.Set<AgentRow>().SingleAsync(row => row.ProjectId == job.ProjectId, cancellationToken);
            if (Open(agent, now) is { } apiKey)
            {
                return await RunAsync(job, agent, apiKey, now, cancellationToken);
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        return null;
    }

    private async Task<AiJobRow?> LockOldestAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var month = AiJobRules.MonthOf(now);
        var names = kinds.Names;
        var found = await db.Database
            .SqlQuery<Guid>(
                $"""
                 SELECT j.id AS "Value"
                   FROM ai_job j JOIN server_agent a ON a.project_id = j.project_id
                  WHERE j.status = 'PENDING' AND j.unattended AND j.next_attempt_at <= {now} AND j.kind = ANY({names})
                    AND a.enabled AND a.key_refused_at IS NULL
                    AND a.monthly_token_budget > (SELECT coalesce(sum(s.input_tokens + s.output_tokens), 0) FROM ai_job s
                                                   WHERE s.project_id = j.project_id AND s.server_agent_tokens_month = {month})
                  ORDER BY j.created_at, j.id
                  LIMIT 1
                    FOR UPDATE OF j SKIP LOCKED
                 """)
            .ToListAsync(cancellationToken);
        return found.Count == 0 ? null : await db.Set<AiJobRow>().SingleAsync(job => job.Id == found[0], cancellationToken);
    }

    private string? Open(AgentRow agent, DateTimeOffset now)
    {
        try
        {
            return keys.Open(agent.KeyCiphertext);
        }
        catch (InvalidOperationException unreadable)
        {
            agent.RefuseKey(AiJobRules.KeyUnreadable, now.UtcDateTime, now);
            LogUnreadableKey(logger, unreadable, agent.ProjectId);
            return null;
        }
    }

    private async Task<AiJobClaimed> RunAsync(
        AiJobRow job, AgentRow agent, string apiKey, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var kind = kinds.Find(job.Kind) ?? throw new InvalidOperationException($"Claimed a job of unregistered kind {job.Kind}.");
        var tokenId = await tokens.ServerAgentAsync(job.ProjectId, cancellationToken);
        job.Claim(null, agent.Provider, agent.Model, now);
        var run = await runs.OpenAsync(job, kind, ServerAgentAccount.UserId, tokenId, cancellationToken);
        AssistTelemetry.Job("claimed", job.Payer);
        LogClaimed(logger, job.Id, job.ProjectId);
        return new AiJobClaimed(
            apiKey, run.Credential, run.Deadline, run.Input, run.Instructions, run.JobId, run.Kind, run.LeaseId, run.MaxSteps,
            run.MaxTokens, agent.Model, ContractEnum.Parse<AiJobClaimedProvider>(agent.Provider), run.Tools);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "AI job {JobId} of project {ProjectId} claimed for its server agent")]
    private static partial void LogClaimed(ILogger logger, Guid jobId, Guid projectId);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "The server agent key of project {ProjectId} cannot be opened; its jobs wait until a key is saved again")]
    private static partial void LogUnreadableKey(ILogger logger, Exception failure, Guid projectId);
}
