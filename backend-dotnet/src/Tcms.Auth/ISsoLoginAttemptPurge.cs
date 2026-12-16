namespace Tcms.Auth;

/// <summary>
/// The only deleter <c>sso_login_attempt</c> has — the Java <c>SsoLoginAttemptPurge</c>: removes every attempt, consumed
/// or not, whose expiry is more than the grace (one hour) behind the clock. A job: it opens its own scope and company.
/// </summary>
public interface ISsoLoginAttemptPurge
{
    /// <summary>One pass now.</summary>
    /// <returns>The rows removed.</returns>
    Task<int> PurgeExpiredAsync(CancellationToken cancellationToken);
}
