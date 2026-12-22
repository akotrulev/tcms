using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.Sorting;

/// <summary>Plan 040's sorting and area-proposal operations. Confirm is for signed-in people; a request carrying a token is 403.</summary>
public static class SortingEndpoints
{
    private const string Sorting = "/projects/{projectId}/sorting";
    private const string Proposals = "/projects/{projectId}/area-proposals";

    public static RouteGroupBuilder MapSortingEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost("/issues/{key}/sorting/confirm", ConfirmAsync);
        api.MapPost(Sorting + "/take", TakeAsync);
        api.MapPost(Sorting + "/apply", ApplyAsync);
        api.MapPost(Sorting + "/request", RequestAsync);
        api.MapGet(Proposals, ListProposalsAsync);
        api.MapPost(Proposals + "/accept", AcceptProposalAsync);
        api.MapPost(Proposals + "/dismiss", DismissProposalAsync);
        return api;
    }

    internal static async Task<IResult> ConfirmAsync(
        string key, HttpContext http, IssueWriteService writes, CancellationToken cancellationToken) =>
        await writes.ConfirmSortingAsync(http.User.UserId(), key, cancellationToken) switch
        {
            IssueWrite.Updated updated => Results.Ok(updated.View),
            var refused => IssueEndpoints.Refusal(refused, "confirm sorted values in this project"),
        };

    internal static async Task<IResult> TakeAsync(
        Guid projectId, SortingTake? body, HttpContext http, SortingService sorting, CancellationToken cancellationToken) =>
        Answer(
            await sorting.TakeAsync(http.User.UserId(), projectId, body?.Limit, cancellationToken),
            "sort issues in this project",
            Results.Ok);

    internal static async Task<IResult> ApplyAsync(
        Guid projectId, SortingAnswers body, HttpContext http, SortingService sorting, CancellationToken cancellationToken) =>
        Answer(
            await sorting.ApplyAsync(http.User.UserId(), projectId, body, cancellationToken),
            "sort issues in this project",
            Results.Ok);

    internal static async Task<IResult> RequestAsync(
        Guid projectId, HttpContext http, SortingService sorting, CancellationToken cancellationToken) =>
        Answer(
            await sorting.RequestAsync(http.User.UserId(), projectId, cancellationToken),
            "queue issues for sorting in this project",
            queued => Results.Accepted((string?)null, queued));

    internal static async Task<IResult> ListProposalsAsync(
        Guid projectId, HttpContext http, AreaProposalService proposals, CancellationToken cancellationToken) =>
        Answer(
            await proposals.ListAsync(http.User.UserId(), projectId, cancellationToken),
            "read this project",
            Results.Ok);

    internal static async Task<IResult> AcceptProposalAsync(
        Guid projectId,
        AreaProposalDecision body,
        HttpContext http,
        AreaProposalService proposals,
        CancellationToken cancellationToken) =>
        Answer(
            await proposals.AcceptAsync(http.User.UserId(), projectId, body, cancellationToken),
            "decide proposed areas in this project",
            Results.Ok);

    internal static async Task<IResult> DismissProposalAsync(
        Guid projectId,
        AreaProposalDismissal body,
        HttpContext http,
        AreaProposalService proposals,
        CancellationToken cancellationToken) =>
        Answer(
            await proposals.DismissAsync(http.User.UserId(), projectId, body, cancellationToken),
            "decide proposed areas in this project",
            _ => Results.NoContent());

    private static IResult Answer<T>(SortingReply<T> reply, string action, Func<T, IResult> success) => reply switch
    {
        SortingReply<T>.Ok ok => success(ok.Value),
        SortingReply<T>.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        SortingReply<T>.Forbidden => ProblemResults.Forbidden($"You do not have permission to {action}."),
        _ => Results.NotFound(),
    };
}
