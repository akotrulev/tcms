using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Assist.Jobs;
using Tcms.Assist.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AgentRow = Tcms.Assist.Persistence.ServerAgent;
using AiJobRow = Tcms.Assist.Persistence.AiJob;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Assist;

/// <summary>One company's part of the daily queue: a job for each project that qualifies.</summary>
internal sealed partial class DigestCompanyQueue(
    TcmsDbContext db,
    ICompanyContext companyContext,
    IAiJobs jobs,
    IOptions<DigestOptions> options,
    TimeProvider time,
    ILogger<DigestCompanyQueue> logger)
{
    private static readonly string[] ChangedTargets = ["issue", "release"];

    /// <returns>How many jobs were stored.</returns>
    /// <remarks>
    /// The whole part is one transaction under a lock on the company, so a pass running beside this one reads what this
    /// one stored.
    /// </remarks>
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var key = $"digest_queue:{companyId:D}";
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        var now = time.GetUtcNow();
        var lastHour = options.Value.LastHourAt(now);
        var candidates = await Candidates(now).ToListAsync(cancellationToken);
        var queued = new List<(Guid ProjectId, Guid JobId)>();
        foreach (var candidate in candidates.Where(candidate => candidate.Qualifies(lastHour)))
        {
            var request = WriteDigestJob.DailyRequestOf(candidate.ProjectId, candidate.ProjectKey, now);
            queued.Add((candidate.ProjectId, await jobs.EnqueueAsync(request, cancellationToken)));
        }

        await transaction.CommitAsync(cancellationToken);
        AssistTelemetry.DigestJobsQueued.Add(queued.Count);
        foreach (var (projectId, jobId) in queued)
        {
            LogQueued(projectId, jobId);
        }

        LogSkipped(candidates.Count - queued.Count);
        return queued.Count;
    }

    /// <summary>Every project of the company that has a server agent, with what decides whether it is queued.</summary>
    private IQueryable<DigestCandidate> Candidates(DateTimeOffset now)
    {
        var month = AiJobRules.MonthOf(now);
        var dayAgo = now.UtcDateTime.AddDays(-1);
        return
            from agent in db.Set<AgentRow>().AsNoTracking()
            join project in db.Set<ProjectEntity>() on agent.ProjectId equals project.Id
            select new DigestCandidate(
                project.Id,
                project.Key,
                project.ArchivedAt != null,
                agent.DailyDigest,
                agent.Enabled,
                agent.KeyRefusedAt != null,
                agent.MonthlyTokenBudget,
                db.Set<AiJobRow>()
                    .Where(job => job.ProjectId == project.Id && job.ServerAgentTokensMonth == month)
                    .Sum(job => job.InputTokens + job.OutputTokens),
                db.Set<AuditEventEntity>().Any(change =>
                    change.ProjectId == project.Id && ChangedTargets.Contains(change.TargetType) && change.OccurredAt >= dayAgo),
                db.Set<AiJobRow>().Any(job =>
                    job.ProjectId == project.Id && job.Kind == WriteDigestJob.KindName
                    && (job.Status == AiJobStatus.Pending || job.Status == AiJobStatus.Running)),
                db.Set<AiJobRow>()
                    .Where(job => job.ProjectId == project.Id && job.Kind == WriteDigestJob.KindName)
                    .Max(job => (DateTime?)job.CreatedAt));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Daily digest of project {ProjectId} queued: AI job {JobId}")]
    private partial void LogQueued(Guid projectId, Guid jobId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "{Skipped} projects with a server agent got no daily digest job")]
    private partial void LogSkipped(int skipped);
}
