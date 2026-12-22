using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;

namespace Tcms.Auth.Social;

/// <summary>
/// <c>/auth/social/**</c> and <c>/me/social-identities/**</c> — the Java <c>SocialController</c> and
/// <c>SocialIdentityController</c>. Both run their service in a child instance scope (plan 026 D24): a social identity is
/// one person's at this instance, and the request's own scope may already be a session's company. The two browser legs
/// answer 302 whatever happens; the <c>/me</c> routes sit behind the session like every other.
/// </summary>
public static class SocialEndpoints
{
    public static RouteGroupBuilder MapSocialEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/auth/social/providers", Providers);
        api.MapGet("/auth/social/{provider}/authorize", AuthorizeAsync);
        api.MapGet("/auth/social/callback", CallbackAsync);
        api.MapGet("/me/social-identities", ListAsync);
        api.MapPost("/me/social-identities/{provider}", BeginLinkAsync).RequireSession();
        api.MapDelete("/me/social-identities/{provider}", UnlinkAsync).RequireSession();
        return api;
    }

    /// <summary>Which buttons to draw: configuration, not data, so no scope is needed.</summary>
    internal static IResult Providers(Microsoft.Extensions.Options.IOptions<SocialOptions> social) =>
        Results.Ok(new SocialProviderList([.. social.Value.ConfiguredProviders.Select(SocialProviders.Wire)]));

    internal static async Task<IResult> AuthorizeAsync(string provider, ChildScopes scopes, CancellationToken cancellationToken) =>
        Results.Redirect(await scopes.InInstanceAsync(async services =>
        {
            var social = services.GetRequiredService<ISocialLoginService>();
            return (SocialProviders.Parse(provider) is { } key ? await social.AuthorizeAsync(key, cancellationToken) : null)
                   ?? social.FailureUrl();
        }));

    internal static async Task<IResult> CallbackAsync(string? state, string? code, ChildScopes scopes, CancellationToken cancellationToken) =>
        Results.Redirect(await scopes.InInstanceAsync(async services =>
        {
            var social = services.GetRequiredService<ISocialLoginService>();
            return await social.CallbackAsync(state, code, cancellationToken) switch
            {
                SocialLoginOutcome.LoggedIn loggedIn => social.LandingUrl(loggedIn.SignedIn),
                SocialLoginOutcome.Linked linked => social.LinkedUrl(linked.Provider),
                _ => social.FailureUrl(),
            };
        }));

    internal static async Task<IResult> ListAsync(HttpContext http, ChildScopes scopes, CancellationToken cancellationToken)
    {
        var caller = http.User.UserId();
        var identities = await scopes.InInstanceAsync(services =>
            services.GetRequiredService<ISocialIdentityService>().IdentitiesOfAsync(caller, cancellationToken));
        return Results.Ok(new SocialIdentityList([.. identities.Select(ViewOf).OfType<SocialIdentity>()]));
    }

    /// <summary>An unknown or unconfigured provider is a 404: there is nothing at that address to link.</summary>
    internal static async Task<IResult> BeginLinkAsync(string provider, HttpContext http, ChildScopes scopes, CancellationToken cancellationToken)
    {
        if (SocialProviders.Parse(provider) is not { } key)
        {
            return Results.NotFound();
        }

        var caller = http.User.UserId();
        var url = await scopes.InInstanceAsync(services =>
            services.GetRequiredService<ISocialLoginService>().BeginLinkAsync(key, caller, cancellationToken));
        return url is null ? Results.NotFound() : Results.Ok(new SocialRedirect(url));
    }

    internal static async Task<IResult> UnlinkAsync(string provider, HttpContext http, ChildScopes scopes, CancellationToken cancellationToken)
    {
        if (SocialProviders.Parse(provider) is not { } key)
        {
            return Results.NotFound();
        }

        var caller = http.User.UserId();
        var outcome = await scopes.InInstanceAsync(services =>
            services.GetRequiredService<ISocialIdentityService>().UnlinkAsync(caller, key, cancellationToken));
        return outcome is SocialUnlinkOutcome.LastCredential
            ? ProblemResults.Conflict(
                "This identity cannot be removed",
                "It is this account's only way to sign in. Set a password or link another provider first.")
            : Results.NoContent();
    }

    private static SocialIdentity? ViewOf(UserSocialIdentity identity) =>
        SocialProviders.Parse(identity.Provider) is { } key
            ? new SocialIdentity(identity.EmailAtLink, Utc(identity.LastLoginAt), Utc(identity.LinkedAt), SocialProviders.Wire(key))
            : null;

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static DateTimeOffset? Utc(DateTime? value) => value is { } at ? Utc(at) : null;
}
