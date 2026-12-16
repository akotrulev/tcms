namespace Tcms.Identity.Pending;

/// <summary>Plan 026 Q1's stand-in for B2's reach question.</summary>
internal sealed class PendingAdminDirectory : IAdminDirectory
{
    public Task<AdminReach> ReachOfAsync(Guid userId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");
}
