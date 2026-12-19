using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>
/// <c>/api-tokens</c> — the Java <c>ApiTokenController</c>. Every verdict is <see cref="ApiTokenService"/>'s; the caller is
/// the session's subject, never a parameter.
/// </summary>
public static class ApiTokenEndpoints
{
    public static RouteGroupBuilder MapApiTokenEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/api-tokens", ListAsync);
        api.MapPost("/api-tokens", IssueAsync);
        api.MapDelete("/api-tokens/{tokenId:guid}", RevokeAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(HttpContext http, ApiTokenService tokens, CancellationToken cancellationToken) =>
        Render(await tokens.ListAsync(http.User.UserId(), cancellationToken));

    internal static async Task<IResult> IssueAsync(
        ApiTokenRequest body, HttpContext http, ApiTokenService tokens, CancellationToken cancellationToken) =>
        await tokens.IssueAsync(http.User.UserId(), body, cancellationToken) switch
        {
            ApiTokenOutcome.Issued issued => Results.Created($"/api/v1/api-tokens/{issued.View.Token.Id:D}", issued.View),
            var outcome => Render(outcome),
        };

    internal static async Task<IResult> RevokeAsync(
        Guid tokenId, HttpContext http, ApiTokenService tokens, CancellationToken cancellationToken) =>
        Render(await tokens.RevokeAsync(http.User.UserId(), tokenId, cancellationToken));

    internal static IResult Render(ApiTokenOutcome outcome) => outcome switch
    {
        ApiTokenOutcome.Listed listed => Results.Ok(listed.Views),
        ApiTokenOutcome.Issued issued => Results.Ok(issued.View),
        ApiTokenOutcome.Revoked => Results.NoContent(),
        ApiTokenOutcome.NotFound => Results.NotFound(),
        ApiTokenOutcome.Forbidden => ProblemResults.Forbidden(
            "You do not have permission to manage this company's API tokens.", "token:issue", ProblemScope.COMPANY),
        ApiTokenOutcome.Invalid invalid => ProblemResults.DetailsNeedCorrecting(invalid.Errors),
        _ => throw new InvalidOperationException($"Unmapped API token outcome {outcome.GetType().Name}."),
    };
}
