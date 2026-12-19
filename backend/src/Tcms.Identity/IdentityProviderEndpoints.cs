using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>
/// <c>/identity-providers</c> — the Java <c>IdentityProviderController</c>. Outside <c>/auth/**</c> on purpose: that prefix
/// is public, and this is administration behind a session and <c>company:idp</c>. The caller is the session's subject and
/// the company the session's; neither is a parameter. There is no delete: <c>enabled = false</c> is the off switch, and
/// federated accounts keep their provider.
/// </summary>
public static class IdentityProviderEndpoints
{
    private const string Forbidden = "You do not have permission to configure this company's identity providers.";

    public static RouteGroupBuilder MapIdentityProviderEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/identity-providers", ListAsync);
        api.MapPost("/identity-providers", RegisterAsync);
        api.MapPut("/identity-providers/{providerId:guid}", UpdateAsync);
        api.MapGet("/identity-providers/email-domains", ListDomainsAsync);
        api.MapPut("/identity-providers/email-domains", ReplaceDomainsAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        HttpContext http, IdentityProviderService providers, CancellationToken cancellationToken) =>
        Respond(await providers.ListAsync(http.User.UserId(), cancellationToken));

    internal static async Task<IResult> RegisterAsync(
        IdentityProviderBody body, HttpContext http, IdentityProviderService providers, CancellationToken cancellationToken) =>
        Respond(await providers.RegisterAsync(http.User.UserId(), body, cancellationToken));

    internal static async Task<IResult> UpdateAsync(
        Guid providerId, IdentityProviderBody body, HttpContext http, IdentityProviderService providers,
        CancellationToken cancellationToken) =>
        Respond(await providers.UpdateAsync(http.User.UserId(), providerId, body, cancellationToken));

    internal static async Task<IResult> ListDomainsAsync(
        HttpContext http, IdentityProviderService providers, CancellationToken cancellationToken) =>
        Respond(await providers.ListDomainsAsync(http.User.UserId(), cancellationToken));

    internal static async Task<IResult> ReplaceDomainsAsync(
        EmailDomainsBody body, HttpContext http, IdentityProviderService providers, CancellationToken cancellationToken) =>
        Respond(await providers.ReplaceDomainsAsync(http.User.UserId(), body.Domains, cancellationToken));

    /// <summary>One mapping over every outcome, so a new outcome is a compile warning here rather than a 200 on a refusal.</summary>
    internal static IResult Respond(IdentityProviderOutcome outcome) => outcome switch
    {
        IdentityProviderOutcome.Listed listed => Results.Ok(listed.Views),
        IdentityProviderOutcome.Registered registered =>
            Results.Created($"/api/v1/identity-providers/{registered.View.Id}", registered.View),
        IdentityProviderOutcome.Saved saved => Results.Ok(saved.View),
        IdentityProviderOutcome.Domains domains => Results.Ok(new EmailDomains(domains.Claimed)),
        IdentityProviderOutcome.NotFound => Results.NotFound(),
        IdentityProviderOutcome.Invalid invalid => ProblemResults.DetailsNeedCorrecting(invalid.Errors),
        IdentityProviderOutcome.Forbidden => ProblemResults.Forbidden(Forbidden, IdentityProviderService.ManageIdp, ProblemScope.COMPANY),
        _ => throw new InvalidOperationException($"Unmapped identity provider outcome {outcome.GetType().Name}."),
    };
}
