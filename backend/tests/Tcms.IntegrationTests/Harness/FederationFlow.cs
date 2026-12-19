using Microsoft.Extensions.DependencyInjection;
using Tcms.Auth;
using Tcms.Identity;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Asks the social sign-in, social identity and purge services what the Java tests asked their beans (plan 026 Q2):
/// each call is one DI scope of <paramref name="host"/>. Sign-in and identity calls run in the instance scope, as the
/// unauthenticated callers do (no company is chosen yet); the purge gets a scope with nothing set, as a hosted job
/// does, and opens what it needs itself.
/// </summary>
public sealed class FederationFlow(TcmsAppFactory host)
{
    public Task<string?> AuthorizeAsync(SocialProviderKey provider, CancellationToken cancellationToken) =>
        InInstanceAsync(services => SocialLogin(services).AuthorizeAsync(provider, cancellationToken));

    public Task<string?> BeginLinkAsync(SocialProviderKey provider, Guid userId, CancellationToken cancellationToken) =>
        InInstanceAsync(services => SocialLogin(services).BeginLinkAsync(provider, userId, cancellationToken));

    public Task<SocialLoginOutcome> CallbackAsync(string? state, string? code, CancellationToken cancellationToken) =>
        InInstanceAsync(services => SocialLogin(services).CallbackAsync(state, code, cancellationToken));

    public Task<string> FailureUrlAsync() => InInstanceAsync(services => Task.FromResult(SocialLogin(services).FailureUrl()));

    public Task<string> LinkedUrlAsync(SocialProviderKey provider) =>
        InInstanceAsync(services => Task.FromResult(SocialLogin(services).LinkedUrl(provider)));

    public Task<SocialLoginResolution> ResolveLoginAsync(
        SocialProviderKey provider, SocialClaims? claims, CancellationToken cancellationToken) =>
        InInstanceAsync(services => SocialIdentities(services).ResolveLoginAsync(provider, claims, cancellationToken));

    public Task<SocialLinkOutcome> LinkAsync(
        Guid userId, SocialProviderKey provider, SocialClaims claims, CancellationToken cancellationToken) =>
        InInstanceAsync(services => SocialIdentities(services).LinkAsync(userId, provider, claims, cancellationToken));

    public Task<SocialUnlinkOutcome> UnlinkAsync(Guid userId, SocialProviderKey provider, CancellationToken cancellationToken) =>
        InInstanceAsync(services => SocialIdentities(services).UnlinkAsync(userId, provider, cancellationToken));

    /// <summary>The providers of <paramref name="userId"/>'s identities, in the order the service lists them.</summary>
    public Task<IReadOnlyList<string>> IdentityProvidersOfAsync(Guid userId, CancellationToken cancellationToken) =>
        InInstanceAsync<IReadOnlyList<string>>(async services =>
        {
            IReadOnlyList<UserSocialIdentity> identities = await SocialIdentities(services).IdentitiesOfAsync(userId, cancellationToken);
            return identities.Select(identity => identity.Provider).ToList();
        });

    /// <summary>One purge pass, from a scope nobody set — the way the hosted job starts.</summary>
    public async Task<int> PurgeExpiredAttemptsAsync(CancellationToken cancellationToken)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISsoLoginAttemptPurge>().PurgeExpiredAsync(cancellationToken);
    }

    private static ISocialLoginService SocialLogin(IServiceProvider services) => services.GetRequiredService<ISocialLoginService>();

    private static ISocialIdentityService SocialIdentities(IServiceProvider services) => services.GetRequiredService<ISocialIdentityService>();

    private async Task<T> InInstanceAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterInstance();
        return await work(scope.ServiceProvider);
    }
}
