using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Execution.Plans;

/// <summary>
/// A project's test plans — the Java <c>PlanController</c>. The gates are the services' (<see cref="ProjectScope"/>): 404, never 403, for a
/// project the caller cannot see, and a 403 that names the action and no permission key.
/// </summary>
public static class PlanEndpoints
{
    private const string Plans = "/projects/{projectId:guid}/plans";
    private const string Plan = Plans + "/{planId:guid}";
    private const string IdempotencyKey = "Idempotency-Key";

    public static RouteGroupBuilder MapPlanEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Plans, ListAsync);
        api.MapPost(Plans, CreateAsync);
        api.MapGet(Plan, DetailAsync);
        api.MapPatch(Plan, UpdateAsync);
        api.MapDelete(Plan, DeleteAsync);
        api.MapPost(Plan + "/clone", CloneAsync);
        api.MapPut(Plan + "/status", SetStatusAsync);
        api.MapPut(Plan + "/archive", ArchiveAsync);
        api.MapGet(Plan + "/statistics", StatisticsAsync);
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

    /// <summary>
    /// <c>aggregation</c> is read as text so that an unknown one answers with the four policies rather than a binding error that
    /// names a type. A blank one is the default.
    /// </summary>
    internal static async Task<IResult> StatisticsAsync(
        Guid projectId, Guid planId, string? aggregation, HttpContext http, IPlanStatistics statistics, CancellationToken cancellationToken)
    {
        if (!QueryChoice.TryParse(aggregation, AggregationPolicy.LATEST, out var policy))
        {
            return QueryChoice.Unknown<AggregationPolicy>("Unknown aggregation policy", "an aggregation policy", aggregation);
        }

        return await statistics.StatisticsAsync(http.User.UserId(), projectId, planId, policy, cancellationToken) is { } found
            ? Results.Ok(found)
            : Results.NotFound();
    }

    /// <summary>A replayed <c>Idempotency-Key</c> answers 200 with the plan it made, and no <c>Location</c>: nothing was created.</summary>
    internal static async Task<IResult> CreateAsync(
        Guid projectId, PlanWriteBody body, HttpContext http, PlanCreateService creates, CancellationToken cancellationToken) =>
        Made(projectId, await creates.CreateAsync(http.User.UserId(), projectId, body, KeyOf(http), cancellationToken));

    /// <summary>The create's statuses, since a clone makes a plan.</summary>
    internal static async Task<IResult> CloneAsync(
        Guid projectId, Guid planId, PlanCloneBody body, HttpContext http, PlanCloneService clones, CancellationToken cancellationToken) =>
        Made(projectId, await clones.CloneAsync(http.User.UserId(), projectId, planId, body, KeyOf(http), cancellationToken));

    /// <summary>
    /// <c>If-Match</c> carries the <c>lockVersion</c> the client read; without one the write is last-write-wins. A header that is
    /// not a number is a 400, not a 409, which would send the client into a reload that cannot succeed.
    /// </summary>
    internal static async Task<IResult> UpdateAsync(
        Guid projectId, Guid planId, PlanWriteBody body, HttpContext http, PlanUpdateService updates, CancellationToken cancellationToken)
    {
        if (!IfMatch.TryParse(http.Request.Headers.IfMatch.ToString(), out var expected))
        {
            return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["If-Match"] = ["Send the plan's lockVersion as the If-Match header, or omit it."],
            });
        }

        return await updates.UpdateAsync(http.User.UserId(), projectId, planId, body, expected, cancellationToken) switch
        {
            PlanWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "edit test plans in this project"),
        };
    }

    internal static async Task<IResult> SetStatusAsync(
        Guid projectId, Guid planId, PlanStatusBody body, HttpContext http, PlanStatusService statuses, CancellationToken cancellationToken) =>
        await statuses.SetStatusAsync(http.User.UserId(), projectId, planId, body, cancellationToken) switch
        {
            PlanWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "make this change to the plan's status"),
        };

    internal static async Task<IResult> ArchiveAsync(
        Guid projectId, Guid planId, PlanArchiveBody body, HttpContext http, PlanArchiveService archives, CancellationToken cancellationToken) =>
        await archives.SetArchivedAsync(http.User.UserId(), projectId, planId, body, cancellationToken) switch
        {
            PlanWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "edit test plans in this project"),
        };

    internal static async Task<IResult> DeleteAsync(
        Guid projectId, Guid planId, HttpContext http, PlanDeleteService deletes, CancellationToken cancellationToken) =>
        await deletes.DeleteAsync(http.User.UserId(), projectId, planId, cancellationToken) switch
        {
            PlanWrite.Deleted => Results.NoContent(),
            var refused => Refusal(refused, "delete test plans in this project"),
        };

    /// <summary>The failure half of every plan write. A success reaching it is a call site that routed wrongly.</summary>
    internal static IResult Refusal(PlanWrite outcome, string action) => outcome switch
    {
        PlanWrite.NotFound => Results.NotFound(),
        PlanWrite.Forbidden => ProblemResults.Forbidden($"You do not have permission to {action}."),
        PlanWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        PlanWrite.Stale => ProblemResults.Stale("plan"),
        PlanWrite.Refused refused => ProblemResults.Conflict("Not possible right now", refused.Message),
        _ => throw new InvalidOperationException($"A {outcome.Name} plan write was mapped as a problem."),
    };

    private static string? KeyOf(HttpContext http)
    {
        var key = http.Request.Headers[IdempotencyKey].ToString().Trim();
        return key.Length == 0 ? null : key;
    }

    private static IResult Made(Guid projectId, PlanWrite outcome) => outcome switch
    {
        PlanWrite.Created created => Results.Created($"/api/v1/projects/{projectId:D}/plans/{created.View.Id:D}", created.View),
        PlanWrite.Replayed replayed => Results.Ok(replayed.View),
        _ => Refusal(outcome, "create test plans in this project"),
    };
}
