using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Identity;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Auth;

/// <summary>
/// Resolves a presented API token to its principal — the Java <c>ApiTokenAuthenticationService</c>: the two-step read the
/// <c>api_token_lookup</c> table exists for, each step in a scope of its own.
/// <list type="number">
/// <item>In the <b>instance</b> scope, the digest is resolved through <see cref="ApiTokenLookup"/>, which is not company
/// owned (ERD §0.1, plan 026 D10): it is read before any company can be known.</item>
/// <item>In <b>that company</b>, the policed <see cref="ApiToken"/> row is read and its lifecycle checked — expiry and
/// revocation decided inside the isolation boundary — and the owner's account must be ACTIVE: deactivating a person stops
/// the credentials they issued.</item>
/// </list>
/// Every refusal is the same null: distinguishable failures on a pre-authentication surface are an oracle on which guessed
/// strings are real credentials.
/// </summary>
/// <remarks>
/// Two scopes, because a scope's company is set once (plan 025 §5) and the request's own scope is entered only on success.
/// The company comes from the token's own row, not the lookup: the row is the record, the lookup an index in front of it.
/// </remarks>
internal sealed class ApiTokenAuthenticator(IServiceScopeFactory scopes, TimeProvider time, IOptions<ApiTokenOptions> options)
{
    /// <param name="presented">The bearer value. Hashed here, and never stored, logged or returned.</param>
    public async Task<ApiTokenPrincipal?> AuthenticateAsync(string presented, CancellationToken cancellationToken)
    {
        if (!ApiTokenSecrets.LooksLikeApiToken(presented))
        {
            return null;
        }

        var lookup = await LookUpAsync(ApiTokenSecrets.Hash(presented), cancellationToken);
        return lookup is null ? null : await AcceptAsync(lookup, cancellationToken);
    }

    /// <summary>
    /// The row a verified assistant credential names (plan 039), in its company: live, one of the two secretless purposes,
    /// still its subject's, and the subject's account ACTIVE. Revoking the row stops every credential that names it.
    /// </summary>
    public async Task<ApiTokenPrincipal?> ResolveAsync(AssistClaims claims, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claims);
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(claims.CompanyId);
        var token = await scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Set<ApiToken>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == claims.TokenId, cancellationToken);
        if (token is null || token.OwnerId != claims.UserId || token.Purpose == ApiTokenPurpose.Api
            || !token.IsUsable(time.GetUtcNow()))
        {
            return null;
        }

        var owner = await scope.ServiceProvider.GetRequiredService<IAppUserRepository>().FindByIdAsync(token.OwnerId, cancellationToken);
        return owner is { IsActive: true }
            ? PrincipalOf(token)
            : null;
    }

    /// <summary>A row as the request carries it, its <c>purpose</c> with it: what a token may run a runbook turns on (plan 045).</summary>
    internal static ApiTokenPrincipal PrincipalOf(ApiToken token) =>
        new(token.Id, token.CompanyId, token.OwnerId, token.RoleId, token.ProjectId, token.Purpose);

    private async Task<ApiTokenLookup?> LookUpAsync(string digest, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterInstance();
        return await scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Set<ApiTokenLookup>().AsNoTracking()
            .SingleOrDefaultAsync(lookup => lookup.TokenHash == digest, cancellationToken);
    }

    /// <summary>
    /// Records the use on the row already loaded — one <c>UPDATE</c> per resolution window, never per request — and only for
    /// a usable token with an active owner: "last used" means last used, not last attempted.
    /// </summary>
    private async Task<ApiTokenPrincipal?> AcceptAsync(ApiTokenLookup lookup, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(lookup.CompanyId);
        var db = scope.ServiceProvider.GetRequiredService<TcmsDbContext>();
        var now = time.GetUtcNow();
        var token = await db.Set<ApiToken>().SingleOrDefaultAsync(row => row.Id == lookup.TokenId, cancellationToken);
        if (token is null || !token.IsUsable(now))
        {
            return null;
        }

        var owner = await scope.ServiceProvider.GetRequiredService<IAppUserRepository>().FindByIdAsync(token.OwnerId, cancellationToken);
        if (owner is not { IsActive: true })
        {
            return null;
        }

        if (token.MarkUsed(now, options.Value.LastUsedResolution))
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return PrincipalOf(token);
    }
}
