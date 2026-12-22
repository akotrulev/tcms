using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Tcms.Assist.Persistence;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Tenancy.Persistence;
using AiJobRow = Tcms.Assist.Persistence.AiJob;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Assist;

/// <summary>Turns a job just claimed into what the gateway runs: a lease, instructions, limits and a credential.</summary>
internal sealed class AiJobRuns(TcmsDbContext db, IAssistantCredentials credentials, TimeProvider time, IIdGenerator ids)
{
    /// <param name="job">The claimed row.</param>
    /// <param name="kind">Its registered kind.</param>
    /// <param name="actorId">Whom the run acts as.</param>
    /// <param name="tokenId">The token row that caps it.</param>
    /// <param name="cancellationToken">Cancels the reads and writes.</param>
    public async Task<AiJobRun> OpenAsync(
        AiJobRow job, IAiJobKind kind, Guid actorId, Guid tokenId, CancellationToken cancellationToken)
    {
        var projectName = await db.Set<ProjectEntity>()
            .Where(project => project.Id == job.ProjectId)
            .Select(project => project.Name)
            .SingleAsync(cancellationToken);
        var input = JsonSerializer.Deserialize<JsonElement>(job.Input);
        var leaseId = ids.NewId();
        await db.DropLeaseAsync(job.Id, cancellationToken);
        db.Add(AiJobLease.Open(leaseId, job.CompanyId, job.Id));
        return new AiJobRun(
            credentials.Issue(actorId, job.CompanyId, tokenId),
            time.GetUtcNow() + AiJobRules.RunTime,
            input,
            kind.Instructions(new AiJobSubject(job.ProjectId, projectName, input)),
            job.Id,
            job.Kind,
            leaseId,
            AiJobRules.MaxSteps,
            AiJobRules.MaxTokens,
            kind.Tools);
    }
}
