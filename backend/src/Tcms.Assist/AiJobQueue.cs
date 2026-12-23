using Microsoft.EntityFrameworkCore;
using Tcms.Assist.Persistence;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Assist;

internal sealed class AiJobQueue(
    TcmsDbContext db, AiJobKinds kinds, ICompanyContext companyContext, TimeProvider time, IIdGenerator ids) : IAiJobs
{
    public async Task<Guid> EnqueueAsync(AiJobRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var kind = kinds.Find(request.Kind)
                   ?? throw new ArgumentException($"'{request.Kind}' is not a registered AI job kind.", nameof(request));
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        await using var own = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        if (request.DedupeKey is { } dedupe && await OpenJobAsync(request, dedupe, cancellationToken) is { } open)
        {
            return open;
        }

        var job = AiJob.Enqueue(
            ids.NewId(), companyId, request.ProjectId, kind.Name, request.Title ?? kind.Title, request.Input?.ToJsonString() ?? "{}",
            request.DedupeKey, request.Unattended, request.RequestedBy, time.GetUtcNow(), request.SubjectId, request.SubjectKey);
        db.Add(job);
        await db.SaveChangesAsync(cancellationToken);
        if (own is not null)
        {
            await own.CommitAsync(cancellationToken);
        }

        return job.Id;
    }

    /// <summary>The open job holding the key, found under a lock so two enqueues do not both insert.</summary>
    private async Task<Guid?> OpenJobAsync(AiJobRequest request, string dedupe, CancellationToken cancellationToken)
    {
        var key = $"ai_job:{request.ProjectId:D}:{request.Kind}:{dedupe}";
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
        return await db.Set<AiJob>()
            .Where(job => job.ProjectId == request.ProjectId && job.Kind == request.Kind && job.DedupeKey == dedupe
                          && (job.Status == AiJobStatus.Pending || job.Status == AiJobStatus.Running))
            .Select(job => (Guid?)job.Id)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
