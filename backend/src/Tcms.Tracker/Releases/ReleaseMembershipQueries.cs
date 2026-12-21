using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases;

/// <summary>The reads <see cref="ReleaseMembership"/> is handed, ungated: the move's own gate has already passed.</summary>
internal static class ReleaseMembershipQueries
{
    /// <summary>The project's stacks that are not archived.</summary>
    public static async Task<IReadOnlyList<Guid>> ActiveStackIdsAsync(
        this TcmsDbContext db, Guid projectId, CancellationToken cancellationToken) =>
        await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stack.ProjectId == projectId && stack.ArchivedAt == null)
            .Select(stack => stack.Id)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// The facts the effect of moving into the <c>DONE</c> role needs, share-locking the stack before it is read so an archive cannot
    /// interleave (plan 036 TP-019). Null when nothing is to be read, or the stack is not this project's.
    /// </summary>
    public static async Task<StackFacts?> StackForEntryAsync(
        this TcmsDbContext db, Guid projectId, bool isEpic, IssuePlacement current, CancellationToken cancellationToken)
    {
        var active = await db.ActiveStackIdsAsync(projectId, cancellationToken);
        return ReleaseMembership.StackToRead(isEpic, current, active) is { } stackId
            ? await db.StackFactsAsync(projectId, stackId, holding: true, cancellationToken)
            : null;
    }
}
