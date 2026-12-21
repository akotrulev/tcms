using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>
/// <c>/me/assistants</c> — the Java <c>MeAssistantsController</c>. The caller's own credentials, so no permission is asked;
/// every row read or revoked is one the caller owns.
/// </summary>
public static class AssistantEndpoints
{
    public static RouteGroupBuilder MapAssistantEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/me/assistants", ListAsync);
        api.MapPost("/me/assistants", ConnectAsync).RefuseAssistantCredential();
        api.MapDelete("/me/assistants/{assistantId:guid}", RevokeAsync).RefuseAssistantCredential();
        return api;
    }

    internal static async Task<IResult> ListAsync(HttpContext http, AssistantService assistants, CancellationToken cancellationToken) =>
        Render(await assistants.ListAsync(http.User.UserId(), cancellationToken));

    internal static async Task<IResult> ConnectAsync(
        AssistantInput body, HttpContext http, AssistantService assistants, CancellationToken cancellationToken) =>
        await assistants.ConnectAsync(http.User.UserId(), body, cancellationToken) switch
        {
            AssistantOutcome.Connected connected =>
                Results.Created($"/api/v1/me/assistants/{connected.View.Assistant.Id:D}", connected.View),
            var outcome => Render(outcome),
        };

    internal static async Task<IResult> RevokeAsync(
        Guid assistantId, HttpContext http, AssistantService assistants, CancellationToken cancellationToken) =>
        Render(await assistants.RevokeAsync(http.User.UserId(), assistantId, cancellationToken));

    internal static IResult Render(AssistantOutcome outcome) => outcome switch
    {
        AssistantOutcome.Listed listed => Results.Ok(listed.Views),
        AssistantOutcome.Connected connected => Results.Ok(connected.View),
        AssistantOutcome.Revoked => Results.NoContent(),
        AssistantOutcome.NotFound => Results.NotFound(),
        AssistantOutcome.Invalid invalid => ProblemResults.DetailsNeedCorrecting(invalid.Errors),
        _ => throw new InvalidOperationException($"Unmapped assistant outcome {outcome.GetType().Name}."),
    };
}
