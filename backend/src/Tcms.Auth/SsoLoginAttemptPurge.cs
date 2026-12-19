using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Auth.Persistence;
using Tcms.Tenancy.Persistence;
using Tcms.Tenancy;

namespace Tcms.Auth;

/// <summary>
/// Deletes sign-in attempts — SSO and social alike — that expired more than <see cref="Grace"/> ago, consumed or not:
/// the Java <c>SsoLoginAttemptPurge</c>. Instance-wide, not per company: the attempt tables are deliberately not
/// company-owned (plan 026 D10), so the purge runs once in an instance scope rather than through
/// <c>CompanyJobScope.ForEachCompanyAsync</c>. The grace keeps a just-failed sign-in's row for whoever is chasing it.
/// </summary>
internal sealed class SsoLoginAttemptPurge(ChildScopes scopes, TimeProvider time) : ISsoLoginAttemptPurge
{
    public static readonly TimeSpan Grace = TimeSpan.FromHours(1);

    public Task<int> PurgeExpiredAsync(CancellationToken cancellationToken) =>
        scopes.InInstanceAsync(async services =>
        {
            var db = services.GetRequiredService<TcmsDbContext>();
            var cutoff = (time.GetUtcNow() - Grace).UtcDateTime;
            var sso = await db.Set<SsoLoginAttempt>().Where(row => row.ExpiresAt < cutoff).ExecuteDeleteAsync(cancellationToken);
            var social = await db.Set<SocialLoginAttempt>().Where(row => row.ExpiresAt < cutoff).ExecuteDeleteAsync(cancellationToken);
            return sso + social;
        });
}
