using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;

namespace Tcms.Auth.Sso;

/// <summary>
/// <c>/auth/providers</c> and <c>/auth/sso/**</c> — the Java <c>SsoController</c>, public because somebody using them has
/// no session yet. Discovery always answers 200 with a list; the two browser legs answer 302 whatever happens, because the
/// caller is a browser mid-redirect with no client to read a status, and one landing keeps the causes alike.
/// </summary>
public static class SsoEndpoints
{
    public static RouteGroupBuilder MapSsoEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost("/auth/providers", ProvidersAsync);
        api.MapGet("/auth/sso/{providerId:guid}/authorize", AuthorizeAsync);
        api.MapGet("/auth/sso/callback", CallbackAsync);
        return api;
    }

    /// <summary>
    /// A POST though it reads nothing: an address in a URL lands in access logs, history and <c>Referer</c> headers, and
    /// this one is typed by somebody who may never sign in.
    /// </summary>
    internal static async Task<IResult> ProvidersAsync(
        ProviderDiscoveryBody body, SsoLoginService sso, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Email))
        {
            return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["email"] = ["must not be blank"],
            });
        }

        var choices = await sso.ProvidersForAsync(body.Email, cancellationToken);
        return Results.Ok(new SsoProviderDiscovery(
        [
            .. choices.Select(choice => new SsoProviderChoice(
                choice.DisplayName,
                choice.ProviderId,
                choice.Kind == ProviderKind.Ldap ? IdentityProviderKind.LDAP : IdentityProviderKind.OIDC)),
        ]));
    }

    internal static async Task<IResult> AuthorizeAsync(Guid providerId, SsoLoginService sso, CancellationToken cancellationToken) =>
        Results.Redirect(await sso.AuthorizeAsync(providerId, cancellationToken) ?? sso.FailureUrl());

    /// <summary>
    /// <strong>No provider in this path</strong>: the state already fixes the attempt, and so the provider and the company,
    /// server-side. A second, caller-supplied copy could only be ignored or trusted, and trusting it is how a callback gets
    /// pointed at somebody else's provider.
    /// </summary>
    internal static async Task<IResult> CallbackAsync(
        string? state, string? code, SsoLoginService sso, CancellationToken cancellationToken) =>
        Results.Redirect(await sso.CallbackAsync(state, code, cancellationToken) is { } signedIn
            ? sso.LandingUrl(signedIn)
            : sso.FailureUrl());
}
