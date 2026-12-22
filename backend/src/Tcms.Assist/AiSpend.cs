using Microsoft.EntityFrameworkCore;
using Tcms.Assist.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Assist;

/// <summary>What a project's server agent has spent in a UTC month.</summary>
internal static class AiSpend
{
    public static Task<long> ServerAgentTokensAsync(
        this TcmsDbContext db, Guid projectId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var month = AiJobRules.MonthOf(now);
        return db.Set<AiJob>()
            .Where(job => job.ProjectId == projectId && job.ServerAgentTokensMonth == month)
            .SumAsync(job => job.InputTokens + job.OutputTokens, cancellationToken);
    }
}
