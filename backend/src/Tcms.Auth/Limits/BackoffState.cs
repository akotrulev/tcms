namespace Tcms.Auth.Limits;

/// <summary>One key's count (the Java <c>AttemptBackoff.State</c>).</summary>
/// <param name="Locks">Locks served since the key was last forgiven — the exponent of the next one.</param>
/// <param name="LockedUntil">When the latest lock ends; kept after it has, because forgiveness is measured from it.</param>
internal sealed record BackoffState(int Attempts, DateTimeOffset WindowStart, int Locks, DateTimeOffset? LockedUntil)
{
    public bool LockedAt(DateTimeOffset now) => LockedUntil is { } until && now < until;
}
