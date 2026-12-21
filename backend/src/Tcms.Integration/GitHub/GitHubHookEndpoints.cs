using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Integration.GitHub;

/// <summary>
/// <c>receiveGithubDelivery</c> (plan 038): GitHub's webhook, with no session and no token. The signature is the credential, so the
/// route is public (<c>Tcms.Auth.PublicRoutes</c> opens it; <c>AllowAnonymous</c> alone would not) and the receiver judges it. The
/// hook id is read from the path as text: a string that is no id answers <c>404</c> like an unknown one, never a framework answer.
/// </summary>
public static class GitHubHookEndpoints
{
    /// <summary>Where GitHub posts, under the API prefix. <c>Tcms.Auth.PublicRoutes.GithubHooks</c> names the same prefix.</summary>
    public const string PublicPath = "/api/v1/hooks/github";

    private const string EventHeader = "X-GitHub-Event";
    private const string SignatureHeader = "X-Hub-Signature-256";

    public static RouteGroupBuilder MapGitHubHookEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost("/hooks/github/{hookId}", ReceiveAsync).AllowAnonymous();
        return api;
    }

    internal static async Task<IResult> ReceiveAsync(
        string hookId, HttpRequest request, GitHubDeliveryReceiver receiver, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(hookId, out var id))
        {
            return Results.NotFound();
        }

        var delivery = new DeliveryRequest(
            request.Headers[EventHeader].ToString(),
            request.Headers[SignatureHeader] is { Count: > 0 } signature ? signature.ToString() : null,
            request.ContentType,
            request.ContentLength,
            request.Body);
        return Render(await receiver.ReceiveAsync(id, delivery, cancellationToken));
    }

    internal static IResult Render(DeliveryOutcome outcome) => outcome switch
    {
        DeliveryOutcome.Unknown => Results.NotFound(),
        DeliveryOutcome.TooLarge => ProblemResults.PayloadTooLarge(
            "The delivery is too large", "A webhook body is read up to 5 MB; this one is over it."),
        DeliveryOutcome.Unsupported => ContainerProblems.For(StatusCodes.Status415UnsupportedMediaType),
        DeliveryOutcome.Refused => Results.Unauthorized(),
        DeliveryOutcome.BadRequest => ProblemResults.BadRequest(
            "The delivery could not be read", "The body is not a JSON pull request with the fields this product reads."),
        DeliveryOutcome.Ping => Results.Ok(),
        DeliveryOutcome.Queued or DeliveryOutcome.Ignored => Results.Accepted(),
        _ => throw new InvalidOperationException($"An unmapped delivery outcome: {outcome}."),
    };
}
