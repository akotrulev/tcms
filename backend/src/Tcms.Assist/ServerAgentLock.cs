using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Assist;

/// <summary>One writer of a project's server agent at a time, until the transaction ends: two first saves would both insert.</summary>
internal static class ServerAgentLock
{
    public static Task LockServerAgentAsync(this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken)
    {
        var key = $"server_agent:{projectId:D}";
        return db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
    }
}
