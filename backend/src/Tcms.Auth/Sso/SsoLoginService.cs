using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Auth.Oidc;
using Tcms.Auth.Persistence;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Identity;
using Tcms.Identity.Persistence;
using Tcms.Tenancy.Persistence;
using Tcms.Tenancy;

namespace Tcms.Auth.Sso;

/// <summary>
/// Company SSO: the authorization-code + PKCE flow, written out — the Java <c>SsoLoginService</c>.
/// </summary>
/// <remarks>
/// <para>Not the framework's OpenID Connect handler: its registrations are static, ours are rows an administrator edits,
/// and TCMS mints its own session at the end. And what must not happen: an issuer's token must never authenticate against
/// this API directly, past the session, the <c>pv</c> epoch and the company claim. The IdP proves who somebody is, once,
/// here.</para>
/// <para><b>Every refusal is the same refusal</b> — unknown or disabled provider, unreachable issuer, bad code, wrong nonce,
/// replayed state, no identity, deactivated account: one null, one landing.</para>
/// </remarks>
internal sealed partial class SsoLoginService(
    ChildScopes scopes,
    OidcDiscovery discovery,
    OidcClient oidc,
    OidcIdTokenVerifier verifier,
    ProviderSecrets secrets,
    SessionTokens tokens,
    IIdGenerator ids,
    IOptions<OidcOptions> options,
    TimeProvider time,
    ILogger<SsoLoginService> logger)
{
    private OidcOptions Settings => options.Value;

    /// <summary>
    /// Which sign-in buttons to offer for an address: the union across every company claiming its domain, with no company
    /// id or name, and an empty list for a domain nobody claims — anything finer is an oracle for the client roster (§6r).
    /// </summary>
    public async Task<IReadOnlyList<ProviderChoice>> ProvidersForAsync(string? email, CancellationToken cancellationToken)
    {
        if (DomainOf(email) is not { } domain)
        {
            return [];
        }

        return await scopes.InInstanceAsync<IReadOnlyList<ProviderChoice>>(async services =>
            await services.GetRequiredService<TcmsDbContext>().Database.SqlQuery<ProviderChoice>(
                    $"""
                     SELECT provider_id AS "ProviderId", display_name AS "DisplayName", kind AS "Kind"
                       FROM tcms_resolve_providers_for_domain({domain})
                     """)
                .ToListAsync(cancellationToken));
    }

    /// <summary>Records an attempt and answers the issuer's authorization URL; null for any reason it could not be built.</summary>
    public Task<string?> AuthorizeAsync(Guid providerId, CancellationToken cancellationToken) =>
        scopes.InInstanceAsync(async services =>
        {
            var db = services.GetRequiredService<TcmsDbContext>();
            var provider = await ProviderResolution.ForProviderAsync(db, providerId, cancellationToken);
            if (provider is not { Enabled: true, ClientId: { } clientId })
            {
                LogAuthorizeRefused(logger, providerId);
                return null;
            }

            if (await discovery.ForIssuerAsync(provider.IssuerUri, cancellationToken) is not { } document)
            {
                return null;
            }

            var (state, nonce, verifierValue) = (FlowSecrets.NewToken(), FlowSecrets.NewToken(), FlowSecrets.NewToken());
            var now = time.GetUtcNow();
            db.Set<SsoLoginAttempt>().Add(SsoLoginAttempt.Begin(
                ids.NewId(), provider.CompanyId, providerId, FlowSecrets.Digest(state), verifierValue, nonce,
                Settings.RedirectUri, now, now + Settings.AttemptValidity));
            await db.SaveChangesAsync(cancellationToken);
            return FlowUrls.OidcAuthorize(document.AuthorizationEndpoint, clientId, Settings.RedirectUri, state, nonce, verifierValue);
        });

    /// <summary>
    /// Completes a sign-in. The order is the security-relevant part: the attempt is claimed by a conditional update that
    /// <strong>commits before the token exchange</strong>, so two callbacks with one state cannot both proceed; the company
    /// is opened from the attempt row; the provider's lifecycle is checked inside it, on the row RLS protects; the code is
    /// exchanged and the token verified before any identity question is asked.
    /// </summary>
    public async Task<SignedIn?> CallbackAsync(string? state, string? code, CancellationToken cancellationToken)
    {
        using var activity = AuthTelemetry.Source.StartActivity(AuthTelemetry.SsoCallbackSpan);
        activity?.SetTag(TelemetryAttributes.Method, AuthTelemetry.MethodSso);
        var signedIn = string.IsNullOrWhiteSpace(state) || string.IsNullOrWhiteSpace(code)
            ? null
            : await ClaimAndCompleteAsync(state, code, activity, cancellationToken);
        AuthTelemetry.CountSignIn(activity, AuthTelemetry.MethodSso, signedIn is null ? AuthTelemetry.OutcomeRefused : AuthTelemetry.OutcomeSuccess);
        return signedIn;
    }

    public string FailureUrl() => FlowUrls.Failure(Settings);

    public string LandingUrl(SignedIn signedIn)
    {
        ArgumentNullException.ThrowIfNull(signedIn);
        return FlowUrls.Landing(Settings, signedIn.Session);
    }

    private async Task<SignedIn?> ClaimAndCompleteAsync(string state, string code, Activity? activity, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var stateHash = FlowSecrets.Digest(state);
        var attempt = await scopes.InInstanceAsync(async services =>
        {
            var db = services.GetRequiredService<TcmsDbContext>();
            var found = await db.Set<SsoLoginAttempt>().AsNoTracking()
                .SingleOrDefaultAsync(row => row.StateHash == stateHash, cancellationToken);
            return found is not null && found.IsUsable(now) && await ClaimAsync(db, found.Id, now, cancellationToken) ? found : null;
        });
        if (attempt is null)
        {
            LogNoUsableAttempt(logger);
            return null;
        }

        activity?.SetTag(TelemetryAttributes.CompanyId, attempt.CompanyId);
        var signedIn = await scopes.InCompanyAsync(attempt.CompanyId, services => CompleteAsync(services, attempt, code, cancellationToken));
        activity?.SetTag(TelemetryAttributes.UserId, signedIn?.UserId);
        return signedIn;
    }

    /// <summary>
    /// A conditional update rather than a read-then-write: two callbacks can both see the attempt unclaimed, and only one can
    /// make this statement report a row, because the database decides.
    /// </summary>
    private static async Task<bool> ClaimAsync(TcmsDbContext db, Guid attemptId, DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.Set<SsoLoginAttempt>()
            .Where(row => row.Id == attemptId && row.ConsumedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.ConsumedAt, now.UtcDateTime), cancellationToken) == 1;

    private async Task<SignedIn?> CompleteAsync(IServiceProvider services, SsoLoginAttempt attempt, string code, CancellationToken cancellationToken)
    {
        var provider = await services.GetRequiredService<TcmsDbContext>().Set<IdentityProvider>()
            .SingleOrDefaultAsync(row => row.Id == attempt.ProviderId && row.Enabled, cancellationToken);
        if (provider is not { IsDirectory: false, ClientId: { } clientId })
        {
            LogNotALiveRoute(logger, attempt.ProviderId);
            return null;
        }

        if (await discovery.ForIssuerAsync(provider.IssuerUri, cancellationToken) is not { } document)
        {
            return null;
        }

        var idToken = await oidc.ExchangeAsync(
            document.TokenEndpoint, clientId, secrets.Open(provider.ClientSecretEncrypted), code, attempt.RedirectUri,
            attempt.CodeVerifier, cancellationToken);
        var verified = await verifier.VerifyAsync(
            new OidcExpectation(provider.Id, provider.IssuerUri, clientId, document.JwksUri, attempt.Nonce), idToken, cancellationToken);
        if (verified is null)
        {
            return null;
        }

        var claims = new FederatedClaims(
            verified.Subject, IdTokenClaims.Text(verified, "email"), IdTokenClaims.EmailVerified(verified), IdTokenClaims.Text(verified, "name"));
        var resolution = await services.GetRequiredService<IFederatedIdentityService>().ResolveAsync(provider, claims, cancellationToken);
        if (resolution is not FederatedResolution.Resolved resolved
            || await services.GetRequiredService<IAppUserRepository>().FindByIdAsync(resolved.UserId, cancellationToken) is not { } user)
        {
            return null;
        }

        LogSignedIn(logger, user.Id, attempt.CompanyId);
        return new SignedIn(user.Id, attempt.CompanyId, tokens.Issue(user.Id, attempt.CompanyId, user.PermissionVersion, rememberMe: false));
    }

    private static string? DomainOf(string? email)
    {
        var at = email?.LastIndexOf('@') ?? -1;
        if (email is null || at < 0 || at == email.Length - 1)
        {
            return null;
        }

        var domain = email[(at + 1)..].Trim().ToLowerInvariant();
        return domain.Length == 0 ? null : domain;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SSO authorize refused for provider {ProviderId}")]
    private static partial void LogAuthorizeRefused(ILogger logger, Guid providerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "SSO callback refused: no usable attempt for the presented state")]
    private static partial void LogNoUsableAttempt(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "SSO callback refused: provider {ProviderId} is not a live route")]
    private static partial void LogNotALiveRoute(ILogger logger, Guid providerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Signed in user {UserId} via SSO with active company {CompanyId}")]
    private static partial void LogSignedIn(ILogger logger, Guid userId, Guid companyId);
}
