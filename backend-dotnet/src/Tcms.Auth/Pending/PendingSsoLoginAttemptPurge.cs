namespace Tcms.Auth.Pending;

/// <summary>Plan 026 Q2's stand-in for B4's purge job.</summary>
internal sealed class PendingSsoLoginAttemptPurge : ISsoLoginAttemptPurge
{
    public Task<int> PurgeExpiredAsync(CancellationToken cancellationToken) => throw new NotImplementedException("B4");
}
