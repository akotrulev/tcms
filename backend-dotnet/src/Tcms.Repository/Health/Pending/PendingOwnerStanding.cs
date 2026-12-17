namespace Tcms.Repository.Health.Pending;

/// <summary>Plan 027 Q7's stand-in for B8's <c>OwnerStanding</c>.</summary>
internal sealed class PendingOwnerStanding : IOwnerStanding
{
    public Task<int> RecomputeOrphanedAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B8");
}
