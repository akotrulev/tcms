using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;

namespace Tcms.Assist;

/// <summary>
/// <c>/assist</c>, the server agent's settings and what an assistant token asks about itself. All but <c>GET /assist</c>
/// answer <c>404</c> with AI off (<see cref="AssistSurface"/>).
/// </summary>
public static partial class AssistEndpoints
{
    private const string Sessions = "/assist/sessions";
    private const string Current = "/me/assistants/current";
    private const string Agent = "/projects/{projectId}/server-agent";
    private const string AgentRoute = "/projects/{projectId:guid}/server-agent";

    public static RouteGroupBuilder MapAssistEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/assist", Status);
        api.MapPost(Sessions, OpenSessionAsync).GateWhenAiIsOff(HttpMethods.Post, Sessions).RequireSession();
        api.MapGet(Current, CurrentAsync).GateWhenAiIsOff(HttpMethods.Get, Current);
        api.MapDelete(Current, RevokeCurrentAsync).GateWhenAiIsOff(HttpMethods.Delete, Current);
        api.MapGet(AgentRoute, ReadAgentAsync)
            .GateWhenAiIsOff(HttpMethods.Get, Agent).RequirePermission("project:read");
        api.MapPut(AgentRoute, SaveAgentAsync)
            .GateWhenAiIsOff(HttpMethods.Put, Agent).RequirePermission("project:settings");
        api.MapDelete(AgentRoute, RemoveAgentAsync)
            .GateWhenAiIsOff(HttpMethods.Delete, Agent).RequirePermission("project:settings");
        api.MapPost(AgentRoute + "/check", CheckAgentAsync)
            .GateWhenAiIsOff(HttpMethods.Post, Agent + "/check").RequirePermission("project:settings");
        api.MapRefinementRequestEndpoints();
        MapJobs(api);
        api.MapCaseSuggestionRequestEndpoint();
        api.MapDigestRequestEndpoint();
        MapGateway(api);
        return api;
    }

    internal static IResult Status(IOptions<AssistOptions> options)
    {
        var assist = options.Value;
        return Results.Ok(new AssistStatus(assist.Enabled, assist.Enabled ? ModelsOf(assist) : []));
    }

    private static IReadOnlyList<AssistModel> ModelsOf(AssistOptions assist) =>
        [.. assist.Models.Select(model => new AssistModel(model.Id, model.Label, ContractEnum.Parse<AssistModelProvider>(model.Provider)))];

    internal static async Task<IResult> OpenSessionAsync(
        AssistantSessionInput body, HttpContext http, AssistantSessionService sessions, CancellationToken cancellationToken) =>
        await sessions.OpenAsync(http.User.UserId(), body.ProjectId, cancellationToken) is { } credential
            ? Results.Ok(credential)
            : Results.NotFound();

    internal static async Task<IResult> CurrentAsync(HttpContext http, IAiTokens tokens, CancellationToken cancellationToken) =>
        await CallingAssistantAsync(http, tokens, cancellationToken) is { } current
            ? Results.Ok(current)
            : NotAnAssistant();

    internal static async Task<IResult> RevokeCurrentAsync(
        HttpContext http, IAiTokens tokens, CancellationToken cancellationToken) =>
        await CallingAssistantAsync(http, tokens, cancellationToken) is { } current
        && await tokens.RevokeAssistantAsync(http.User.UserId(), current.TokenId, cancellationToken)
            ? Results.NoContent()
            : NotAnAssistant();

    internal static async Task<IResult> ReadAgentAsync(
        Guid projectId, HttpContext http, ServerAgentService agents, CancellationToken cancellationToken) =>
        Results.Ok(await agents.ReadAsync(http.User.UserId(), projectId, cancellationToken));

    internal static async Task<IResult> SaveAgentAsync(
        Guid projectId, ServerAgentBody body, HttpContext http, ServerAgentService agents, CancellationToken cancellationToken) =>
        await agents.SaveAsync(http.User.UserId(), projectId, body, cancellationToken) switch
        {
            ServerAgentSave.Saved saved => Results.Ok(saved.View),
            ServerAgentSave.Invalid invalid => ProblemResults.DetailsNeedCorrecting(invalid.Errors),
            var outcome => throw new InvalidOperationException($"Unmapped server agent outcome {outcome.GetType().Name}."),
        };

    internal static async Task<IResult> RemoveAgentAsync(
        Guid projectId, HttpContext http, ServerAgentService agents, CancellationToken cancellationToken)
    {
        await agents.RemoveAsync(http.User.UserId(), projectId, cancellationToken);
        return Results.NoContent();
    }

    internal static async Task<IResult> CheckAgentAsync(
        Guid projectId, HttpContext http, ServerAgentService agents, IAiJobs queue, AiJobReader reader,
        CancellationToken cancellationToken)
    {
        if (!await agents.IsConfiguredAsync(projectId, cancellationToken))
        {
            return ProblemResults.ServerAgentNotConfigured();
        }

        var jobId = await queue.EnqueueAsync(
            new AiJobRequest(
                projectId, AgentCheckJobKind.KindName, http.User.UserId(), Unattended: true, AgentCheckJobKind.KindName),
            cancellationToken);
        return await reader.FindAsync(projectId, jobId, cancellationToken) is { } job
            ? Results.Accepted((string?)null, job)
            : Results.NotFound();
    }

    /// <summary>The assistant token that is calling; null for a session, a CI credential or an assistant credential.</summary>
    private static async Task<CurrentAssistant?> CallingAssistantAsync(
        HttpContext http, IAiTokens tokens, CancellationToken cancellationToken) =>
        !http.User.HasClaim(claim => claim.Type == TcmsClaims.Assistant)
        && Guid.TryParse(http.User.FindFirst(TcmsClaims.Token)?.Value, out var tokenId)
            ? await tokens.CurrentAssistantAsync(tokenId, cancellationToken)
            : null;

    private static ProblemResult NotAnAssistant() => ProblemResults.Forbidden("Only an assistant token can do this.");
}
