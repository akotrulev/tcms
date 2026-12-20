using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tracker.Releases;

/// <summary>
/// Row locks that decide a stack's writes one after the other. A write that reads a stack's state and then changes it (archive,
/// unarchive, delete, rename) holds <see cref="LockStackAsync"/> before it reads; a write that places an issue in the stack's open
/// release holds <see cref="ShareStackAsync"/> before it reads whether the stack is still active, so an archive and a targeting
/// cannot both succeed (plan 036 AC5).
/// </summary>
internal static class StackLock
{
    public static Task LockStackAsync(this TcmsDbContext db, Guid stackId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM stack WHERE id = {stackId} FOR UPDATE", cancellationToken);

    public static Task ShareStackAsync(this TcmsDbContext db, Guid stackId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM stack WHERE id = {stackId} FOR SHARE", cancellationToken);

    /// <summary>Every stack of the project, in id order so two callers cannot deadlock on each other.</summary>
    public static Task LockStacksOfAsync(this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"SELECT id FROM stack WHERE project_id = {projectId} ORDER BY id FOR UPDATE", cancellationToken);
}
