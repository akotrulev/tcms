using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Auth.Oidc;
using Tcms.Auth.Persistence;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Identity;
using Tcms.Tenancy.Persistence;

namespace Tcms.Auth.Social;

/// <summary>
/// Sign in with GitHub, GitLab or Google, and link one to an account — the Java <c>SocialLoginService</c>. Instance-scoped,
/// like the account it reaches: a social identity is one person's at this instance, not any company's.
/// </summary>
/// <remarks>
/// <para><b>Two intents, one callback.</b> LOGIN and LINK are told apart by the attempt row, never by the URL; a LINK is
/// bound to the caller who began it, so a link callback cannot attach an identity to whoever completes it.</para>
/// <para><b>Every failure is one failure</b>: one landing, one opaque marker.</para>
/// </remarks>
internal sealed partial class SocialLoginService(
    TcmsDbContext db,
    ISocialIdentityService identities,
    IAppUserRepository users,
    ICompanyMembershipRepository memberships,
    OidcDiscovery discovery,
    OidcClient oidc,
    OidcIdTokenVerifier verifier,
    GithubUserClient github,
    SessionTokens tokens,
    IIdGenerator ids,
    IOptions<SocialOptions> social,
    IOptions<OidcOptions> oidcOptions,
    TimeProvider time,
    ILogger<SocialLoginService> logger) : ISocialLoginService
{
    private const string GithubScope = "read:user user:email";

    private SocialOptions Providers => social.Value;

    private OidcOptions Flow => oidcOptions.Value;

    public IReadOnlyList<SocialProviderKey> ConfiguredProviders => Providers.ConfiguredProviders;

    public Task<string?> AuthorizeAsync(SocialProviderKey provider, CancellationToken cancellationToken) =>
        BeginAsync(provider, SocialLoginAttempt.IntentLogin, null, cancellationToken);

    public Task<string?> BeginLinkAsync(SocialProviderKey provider, Guid userId, CancellationToken cancellationToken) =>
        BeginAsync(provider, SocialLoginAttempt.IntentLink, userId, cancellationToken);

    public async Task<SocialLoginOutcome> CallbackAsync(string? state, string? code, CancellationToken cancellationToken)
    {
        using var activity = AuthTelemetry.Source.StartActivity(AuthTelemetry.SocialCallbackSpan);
        activity?.SetTag(TelemetryAttributes.Method, AuthTelemetry.MethodSocial);
        var outcome = string.IsNullOrWhiteSpace(state) || string.IsNullOrWhiteSpace(code)
            ? new SocialLoginOutcome.Failed()
            : await ClaimAndCompleteAsync(state, code, activity, cancellationToken);
        AuthTelemetry.CountSignIn(
            activity, AuthTelemetry.MethodSocial, outcome is SocialLoginOutcome.Failed ? AuthTelemetry.OutcomeRefused : AuthTelemetry.OutcomeSuccess);
        return outcome;
    }

    public string FailureUrl() => FlowUrls.Failure(Flow);

    public string LandingUrl(SocialSignedIn signedIn)
    {
        ArgumentNullException.ThrowIfNull(signedIn);
        return FlowUrls.Landing(Flow, new Session(signedIn.SessionToken, signedIn.ExpiresAt));
    }

    public string LinkedUrl(SocialProviderKey provider) =>
        $"{Flow.SpaCallback}#linked={FlowUrls.Encode(SocialProviders.Stored(provider))}";

    private async Task<string?> BeginAsync(SocialProviderKey provider, string intent, Guid? userId, CancellationToken cancellationToken)
    {
        if (Providers.ClientFor(provider) is not { } client)
        {
            LogNotConfigured(logger, provider);
            return null;
        }

        var (state, nonce, verifierValue) = (FlowSecrets.NewToken(), FlowSecrets.NewToken(), FlowSecrets.NewToken());
        var redirectUri = Flow.SocialRedirectUri;
        var url = await AuthorizeUrlAsync(provider, client.ClientId, redirectUri, state, nonce, verifierValue, cancellationToken);
        if (url is null)
        {
            return null;
        }

        var now = time.GetUtcNow();
        db.Set<SocialLoginAttempt>().Add(SocialLoginAttempt.Begin(
            ids.NewId(), SocialProviders.Stored(provider), intent, userId, FlowSecrets.Digest(state), verifierValue, nonce, redirectUri, now,
            now + Flow.AttemptValidity));
        await db.SaveChangesAsync(cancellationToken);
        return url;
    }

    /// <summary>
    /// GitHub's page takes no nonce and no PKCE challenge: what proves the person there is the confidential exchange, not a
    /// signed token. The OIDC providers get the full request.
    /// </summary>
    private async Task<string?> AuthorizeUrlAsync(
        SocialProviderKey provider, string clientId, string redirectUri, string state, string nonce, string verifierValue,
        CancellationToken cancellationToken)
    {
        if (Providers.IssuerOf(provider) is not { } issuer)
        {
            return $"{Providers.Github.AuthorizeUrl}?client_id={FlowUrls.Encode(clientId)}&redirect_uri={FlowUrls.Encode(redirectUri)}"
                   + $"&scope={FlowUrls.Encode(GithubScope)}&state={FlowUrls.Encode(state)}";
        }

        return await discovery.ForIssuerAsync(issuer, cancellationToken) is { } document
            ? FlowUrls.OidcAuthorize(document.AuthorizationEndpoint, clientId, redirectUri, state, nonce, verifierValue)
            : null;
    }

    private async Task<SocialLoginOutcome> ClaimAndCompleteAsync(string state, string code, Activity? activity, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var stateHash = FlowSecrets.Digest(state);
        var attempt = await db.Set<SocialLoginAttempt>().AsNoTracking().SingleOrDefaultAsync(row => row.StateHash == stateHash, cancellationToken);
        if (attempt is null || !attempt.IsUsable(now) || SocialProviders.Parse(attempt.Provider) is not { } provider)
        {
            LogNoUsableAttempt(logger);
            return new SocialLoginOutcome.Failed();
        }

        var claimed = await db.Set<SocialLoginAttempt>()
            .Where(row => row.Id == attempt.Id && row.ConsumedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.ConsumedAt, now.UtcDateTime), cancellationToken);
        if (claimed != 1)
        {
            LogAlreadyConsumed(logger, attempt.Id);
            return new SocialLoginOutcome.Failed();
        }

        if (await AssertIdentityAsync(attempt, provider, code, cancellationToken) is not { } claims)
        {
            return new SocialLoginOutcome.Failed();
        }

        return attempt.Intent == SocialLoginAttempt.IntentLink && attempt.UserId is { } linker
            ? await CompleteLinkAsync(linker, provider, claims, cancellationToken)
            : attempt.Intent == SocialLoginAttempt.IntentLogin
                ? await CompleteLoginAsync(provider, claims, activity, cancellationToken)
                : new SocialLoginOutcome.Failed();
    }

    private async Task<SocialClaims?> AssertIdentityAsync(
        SocialLoginAttempt attempt, SocialProviderKey provider, string code, CancellationToken cancellationToken)
    {
        if (Providers.ClientFor(provider) is not { } client)
        {
            return null;
        }

        if (Providers.IssuerOf(provider) is not { } issuer)
        {
            return await github.IdentityForAsync(client.ClientId, client.ClientSecret, code, attempt.RedirectUri, cancellationToken) is { } person
                ? new SocialClaims(person.Subject, person.Email, person.Name)
                : null;
        }

        if (await discovery.ForIssuerAsync(issuer, cancellationToken) is not { } document)
        {
            return null;
        }

        var idToken = await oidc.ExchangeAsync(
            document.TokenEndpoint, client.ClientId, client.ClientSecret, code, attempt.RedirectUri, attempt.CodeVerifier, cancellationToken);
        var verified = await verifier.VerifyAsync(
            new OidcExpectation(LogHandleOf(provider), issuer, client.ClientId, document.JwksUri, attempt.Nonce), idToken, cancellationToken);
        return verified is null
            ? null
            : new SocialClaims(verified.Subject, IdTokenClaims.Text(verified, "email"), IdTokenClaims.Text(verified, "name"));
    }

    private async Task<SocialLoginOutcome> CompleteLoginAsync(
        SocialProviderKey provider, SocialClaims claims, Activity? activity, CancellationToken cancellationToken)
    {
        if (await identities.ResolveLoginAsync(provider, claims, cancellationToken) is not SocialLoginResolution.Resolved resolved
            || await users.FindByIdAsync(resolved.UserId, cancellationToken) is not { } user)
        {
            return new SocialLoginOutcome.Failed();
        }

        var companies = await memberships.FindCompanyIdsForUserAsync(user.Id, cancellationToken);
        Guid? companyId = companies.Count == 0 ? null : companies[0];
        activity?.SetTag(TelemetryAttributes.UserId, user.Id);
        LogSignedIn(logger, user.Id, companyId);
        var session = tokens.Issue(user.Id, companyId, user.PermissionVersion, rememberMe: false);
        return new SocialLoginOutcome.LoggedIn(new SocialSignedIn(user.Id, companyId, session.Token, session.ExpiresAt));
    }

    private async Task<SocialLoginOutcome> CompleteLinkAsync(
        Guid userId, SocialProviderKey provider, SocialClaims claims, CancellationToken cancellationToken) =>
        await identities.LinkAsync(userId, provider, claims, cancellationToken) is SocialLinkOutcome.Linked
            ? new SocialLoginOutcome.Linked(provider)
            : new SocialLoginOutcome.Failed();

    /// <summary>
    /// The verifier's log handle for a provider that is no row: a name-based id (the Java's
    /// <c>UUID.nameUUIDFromBytes("social:" + provider)</c>, an MD5 version-3 UUID), stable across restarts.
    /// </summary>
    internal static Guid LogHandleOf(SocialProviderKey provider)
    {
#pragma warning disable CA5351 // MD5 names a log handle, as RFC 4122 version 3 requires; it protects nothing.
        var hash = MD5.HashData(Encoding.UTF8.GetBytes($"social:{SocialProviders.Stored(provider)}"));
#pragma warning restore CA5351
        hash[6] = (byte)((hash[6] & 0x0f) | 0x30);
        hash[8] = (byte)((hash[8] & 0x3f) | 0x80);
        return new Guid(hash, bigEndian: true);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Social authorize refused: {Provider} is not configured")]
    private static partial void LogNotConfigured(ILogger logger, SocialProviderKey provider);

    [LoggerMessage(Level = LogLevel.Information, Message = "Social callback refused: no usable attempt for the presented state")]
    private static partial void LogNoUsableAttempt(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Social callback refused: attempt {AttemptId} was already consumed")]
    private static partial void LogAlreadyConsumed(ILogger logger, Guid attemptId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Signed in user {UserId} via social with active company {CompanyId}")]
    private static partial void LogSignedIn(ILogger logger, Guid userId, Guid? companyId);
}
