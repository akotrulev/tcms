using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>
/// <c>/projects/{projectId}/stacks</c> and <c>/stacks/{stackId}</c> (plan 036): reading costs <c>project:read</c>, every write
/// <c>project:settings</c>; a stack's test procedure also takes a signed-in person. The refusals are mapped once, in
/// <see cref="Written"/>.
/// </summary>
public static class StackEndpoints
{
    private const string Stacks = "/projects/{projectId}/stacks";
    private const string OneStack = "/stacks/{stackId}";
    private const string MayNotRead = "You do not have permission to read this project's stacks.";
    private const string MayNotManage = "You do not have permission to manage this project's stacks.";

    public static RouteGroupBuilder MapStackEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Stacks, ListAsync);
        api.MapPost(Stacks, CreateAsync);
        api.MapPut(Stacks + "/order", ReorderAsync);
        api.MapPatch(OneStack, UpdateAsync);
        api.MapPost(OneStack + "/archive", ArchiveAsync);
        api.MapPost(OneStack + "/unarchive", UnarchiveAsync);
        api.MapDelete(OneStack, DeleteAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, bool? includeArchived, HttpContext http, StackService stacks, CancellationToken cancellationToken) =>
        await stacks.ListAsync(http.User.UserId(), projectId, includeArchived ?? false, cancellationToken) switch
        {
            TrackerGate<IReadOnlyList<Stack>>.Allowed allowed => Results.Ok(allowed.Value),
            TrackerGate<IReadOnlyList<Stack>>.Denied => ProblemResults.Forbidden(MayNotRead),
            _ => Results.NotFound(),
        };

    internal static async Task<IResult> CreateAsync(
        Guid projectId, StackBody? body, HttpContext http, StackService stacks, CancellationToken cancellationToken) =>
        Written(await stacks.CreateAsync(
            http.User.UserId(), projectId, body, http.Request.Headers["Idempotency-Key"].ToString(), cancellationToken));

    internal static async Task<IResult> ReorderAsync(
        Guid projectId, StackOrderBody? body, HttpContext http, StackService stacks, CancellationToken cancellationToken) =>
        Written(await stacks.ReorderAsync(http.User.UserId(), projectId, body, cancellationToken));

    /// <summary>The body is read twice: as the record, and as a node that says whether the procedure was sent.</summary>
    internal static async Task<IResult> UpdateAsync(
        Guid stackId, JsonElement body, HttpContext http, StackService stacks, CancellationToken cancellationToken)
    {
        var patch = new PatchBody(body);
        StackNameBody request;
        try
        {
            request = patch.As<StackNameBody>();
        }
        catch (MalformedBodyException)
        {
            return ProblemResults.BadRequest(FieldErrors.One("body", "The request body could not be read as a stack."));
        }

        return Written(await stacks.UpdateAsync(
            http.User.UserId(), stackId, request, patch.Has("testProcedure"), cancellationToken));
    }

    internal static async Task<IResult> ArchiveAsync(
        Guid stackId, HttpContext http, StackService stacks, CancellationToken cancellationToken) =>
        Written(await stacks.ArchiveAsync(http.User.UserId(), stackId, cancellationToken));

    internal static async Task<IResult> UnarchiveAsync(
        Guid stackId, HttpContext http, StackService stacks, CancellationToken cancellationToken) =>
        Written(await stacks.UnarchiveAsync(http.User.UserId(), stackId, cancellationToken));

    internal static async Task<IResult> DeleteAsync(
        Guid stackId, HttpContext http, StackService stacks, CancellationToken cancellationToken) =>
        Written(await stacks.DeleteAsync(http.User.UserId(), stackId, cancellationToken));

    private static IResult Written(TrackerGate<StackOutcome> gate) =>
        gate switch
        {
            TrackerGate<StackOutcome>.Allowed allowed => allowed.Value switch
            {
                StackOutcome.Created created => Results.Created($"/api/v1/stacks/{created.View.Id:D}", created.View),
                StackOutcome.Replayed replayed => Results.Ok(replayed.View),
                StackOutcome.Written stored => Results.Ok(stored.View),
                StackOutcome.Reordered reordered => Results.Ok(reordered.Views),
                StackOutcome.Deleted => Results.NoContent(),
                StackOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
                StackOutcome.NameTaken taken => ProblemResults.StackNameTaken(taken.Name),
                StackOutcome.InUse inUse => ProblemResults.StackInUse(inUse.Detail),
                StackOutcome.HasHistory history => ProblemResults.StackHasHistory(history.Detail),
                StackOutcome.OrderIncomplete order => ProblemResults.StackOrderIncomplete(order.Detail),
                StackOutcome.Stale => ProblemResults.Stale("stack"),
                StackOutcome.PersonRequired => ProblemResults.PersonRequired(),
                var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
            },
            TrackerGate<StackOutcome>.Denied => ProblemResults.Forbidden(MayNotManage),
            _ => Results.NotFound(),
        };
}
