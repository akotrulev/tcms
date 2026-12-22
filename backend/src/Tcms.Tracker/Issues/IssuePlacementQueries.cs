using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Releases;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Issues;

/// <summary>The reads <see cref="IssueReleaseRules"/> is handed: ungated, because the issue's own gate has already passed.</summary>
internal static class IssuePlacementQueries
{
    /// <summary>
    /// The project's stack and its open release, or null when the project has no such stack. A caller that is about to place an
    /// issue in the open release passes <paramref name="holding"/>: the membership lock is taken first, so neither an archive that
    /// deletes the open release (plan 036 AC5) nor a cut (plan 041) can interleave.
    /// </summary>
    public static async Task<StackFacts?> StackFactsAsync(
        this TcmsDbContext db, Guid projectId, Guid stackId, bool holding, CancellationToken cancellationToken)
    {
        if (holding)
        {
            await db.HoldMembershipAsync([stackId], cancellationToken);
        }

        var stack = await db.Set<StackRow>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == stackId && row.ProjectId == projectId, cancellationToken);
        if (stack is null)
        {
            return null;
        }

        var open = await db.Set<ReleaseRow>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.StackId == stackId && row.Status == nameof(ReleaseStatus.OPEN), cancellationToken);
        return new StackFacts(stack.Id, stack.Name, stack.ArchivedAt is not null, open is null ? null : SlotOf(open));
    }

    /// <summary>The release an issue targets now, or null for none.</summary>
    public static async Task<ReleaseSlot?> ReleaseSlotAsync(this TcmsDbContext db, Guid? releaseId, CancellationToken cancellationToken)
    {
        if (releaseId is not { } id)
        {
            return null;
        }

        var release = await db.Set<ReleaseRow>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        return release is null ? null : SlotOf(release);
    }

    private static ReleaseSlot SlotOf(ReleaseRow release) =>
        new(release.Id, release.StackId, release.Version, Enum.Parse<ReleaseStatus>(release.Status));
}
