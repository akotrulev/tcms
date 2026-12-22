using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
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
    /// The one membership lock (plan 041 §2). A write that may put an issue into a stack's open release, target it or take it out
    /// calls this in its transaction before it reads the release or locks an issue: each stack share-locked in id order, then its
    /// open release. A cut holds that release for update, so the two take turns, in the order the cut itself locks.
    /// </summary>
    public static async Task HoldMembershipAsync(
        this TcmsDbContext db, IEnumerable<Guid> stackIds, CancellationToken cancellationToken)
    {
        foreach (var stackId in stackIds.Distinct().Order())
        {
            await db.ShareStackAsync(stackId, cancellationToken);
            await ReleaseMembership.LockedOpenReleaseAsync(() => db.OpenReleaseForShare(stackId).ToListAsync(cancellationToken));
        }
    }

    /// <summary>
    /// <see cref="HoldMembershipAsync"/> for one issue's stack, and the one it is being given, then the issue read again: a cut
    /// that was waited for may have moved it. Call it before the issue is changed and before any of its values are used.
    /// </summary>
    /// <returns>False when the issue was deleted meanwhile.</returns>
    public static async Task<bool> HoldMembershipOfAsync(
        this TcmsDbContext db, IssueRow issue, Guid? newStackId, CancellationToken cancellationToken)
    {
        await db.HoldMembershipAsync(new[] { issue.StackId, newStackId }.OfType<Guid>(), cancellationToken);
        await db.Entry(issue).ReloadAsync(cancellationToken);
        return issue.DeletedAt is null;
    }

    /// <summary>
    /// The row lock a step of a cut release takes before it reads anything it decides on: it conflicts with the lock a verdict
    /// and an area write hold, so they take turns (plan 043).
    /// </summary>
    public static Task LockReleaseAsync(this TcmsDbContext db, Guid releaseId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {releaseId} FOR UPDATE", cancellationToken);

    /// <summary>Run as it stands: composing over it would put <c>FOR SHARE</c> inside a subquery.</summary>
    internal static IQueryable<Guid> OpenReleaseForShare(this TcmsDbContext db, Guid stackId) =>
        db.Database.SqlQuery<Guid>(
            $"SELECT id AS \"Value\" FROM release WHERE stack_id = {stackId} AND status = 'OPEN' FOR SHARE");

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
