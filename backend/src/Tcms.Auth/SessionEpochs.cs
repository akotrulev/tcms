using Microsoft.Extensions.DependencyInjection;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Auth;

/// <summary>
/// Whether a verified session is still the account's — the Java <c>PermissionVersionFilter</c>'s comparison. A signed
/// token is valid until it expires, so without this a revoked grant, a deactivation or "sign out everywhere" would survive
/// until it lapsed. The account must be ACTIVE and its <c>pv</c> epoch equal to the token's; the status check stays though
/// deactivation also bumps the epoch, because it holds if a future path forgets the bump.
/// </summary>
/// <remarks>
/// Asked in a scope of its own, in the instance scope: <c>app_user</c> is instance-level, and the request's scope is not
/// entered until the credential has passed — the company is entered once, on success, never before a refusal.
/// </remarks>
internal sealed class SessionEpochs(IServiceScopeFactory scopes)
{
    public async Task<bool> IsCurrentAsync(Guid userId, int permissionVersion, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterInstance();
        var user = await scope.ServiceProvider.GetRequiredService<IAppUserRepository>().FindByIdAsync(userId, cancellationToken);
        return user is { IsActive: true } && user.PermissionVersion == permissionVersion;
    }
}
