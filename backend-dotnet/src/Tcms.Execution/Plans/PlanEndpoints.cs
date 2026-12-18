using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Execution.Plans;

/// <summary>
/// A project's test plans — the Java <c>PlanController</c>'s list, detail and create; edit, status, clone, archive and delete
/// arrive with plan 028 B3, statistics with B7. The gates are the services' (<see cref="ProjectScope"/>): 404, never 403, for a
/// project the caller cannot see, and a 403 that names the action and no permission key.
/// </summary>
public static class PlanEndpoints
{
    private const string Plans = "/projects/{projectId:guid}/plans";
    private const string IdempotencyKey = "Idempotency-Key";

    public static RouteGroupBuilder MapPlanEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Plans, ListAsync);
        api.MapPost(Plans, CreateAsync);
        api.MapGet(Plans + "/{planId:guid}", DetailAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, bool? archived, HttpContext http, PlanService plans, CancellationToken cancellationToken) =>
        await plans.ListAsync(http.User.UserId(), projectId, archived ?? false, cancellationToken) is { } list
            ? Results.Ok(list)
            : Results.NotFound();

    internal static async Task<IResult> DetailAsync(
        Guid projectId, Guid planId, HttpContext http, PlanService plans, CancellationToken cancellationToken) =>
        await plans.FindOneAsync(http.User.UserId(), projectId, planId, cancellationToken) is { } plan
            ? Results.Ok(plan)
            : Results.NotFound();

    /// <summary>A replayed <c>Idempotency-Key</c> answers 200 with the plan it made, and no <c>Location</c>: nothing was created.</summary>
    internal static async Task<IResult> CreateAsync(
        Guid projectId, PlanWriteBody body, HttpContext http, PlanCreateService creates, CancellationToken cancellationToken)
    {
        var key = http.Request.Headers[IdempotencyKey].ToString().Trim();
        return await creates.CreateAsync(http.User.UserId(), projectId, body, key.Length == 0 ? null : key, cancellationToken) switch
        {
            PlanWrite.Created created => Results.Created($"/api/v1/projects/{projectId:D}/plans/{created.View.Id:D}", created.View),
            PlanWrite.Replayed replayed => Results.Ok(replayed.View),
            var refused => Refusal(refused, "create test plans in this project"),
        };
    }

    /// <summary>The failure half of every plan write. A success reaching it is a call site that routed wrongly.</summary>
    internal static IResult Refusal(PlanWrite outcome, string action) => outcome switch
    {
        PlanWrite.NotFound => Results.NotFound(),
        PlanWrite.Forbidden => ProblemResults.Forbidden($"You do not have permission to {action}."),
        PlanWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        _ => throw new InvalidOperationException($"A {outcome.Name} plan write was mapped as a problem."),
    };
}
