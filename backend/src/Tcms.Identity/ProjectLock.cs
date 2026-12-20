using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

internal static class ProjectLock
{
    /// <summary>
    /// Holds the project row until the caller's transaction ends, so two writes to who is on it are decided one after the
    /// other and the second reads what the first committed (plan 034: two Managers cannot demote each other at once).
    /// </summary>
    public static Task LockProjectAsync(this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM project WHERE id = {projectId} FOR UPDATE", cancellationToken);
}
