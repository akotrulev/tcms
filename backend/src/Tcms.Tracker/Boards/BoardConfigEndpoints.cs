using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>
/// <c>/projects/{projectId}/boards</c> and <c>/boards/{boardId}</c> — the Java <c>BoardConfigController</c>. The reads are gated
/// on visibility alone; the three writes are <c>project:settings</c>.
/// </summary>
public static class BoardConfigEndpoints
{
    private const string Boards = "/projects/{projectId}/boards";
    private const string OneBoard = "/boards/{boardId}";

    public static RouteGroupBuilder MapBoardConfigEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Boards + "/coverage", CoverageAsync);
        api.MapGet(Boards, ListAsync);
        api.MapPost(Boards, CreateAsync);
        api.MapGet(OneBoard, GetAsync);
        api.MapPatch(OneBoard, UpdateAsync);
        api.MapDelete(OneBoard, DeleteAsync);
        return api;
    }

    internal static async Task<IResult> CoverageAsync(
        Guid projectId, HttpContext http, IBoardCoverageService coverage, CancellationToken cancellationToken) =>
        await coverage.CoverageOfAsync(http.User.UserId(), projectId, cancellationToken) is { } matrix
            ? Results.Ok(matrix)
            : Results.NotFound();

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, IBoardConfigService boards, CancellationToken cancellationToken) =>
        await boards.ListAsync(http.User.UserId(), projectId, cancellationToken) is { } summaries
            ? Results.Ok(summaries)
            : Results.NotFound();

    internal static async Task<IResult> CreateAsync(
        Guid projectId, BoardInput input, HttpContext http, IBoardConfigService boards, CancellationToken cancellationToken) =>
        Answer(await boards.CreateAsync(http.User.UserId(), projectId, input, cancellationToken), StatusCodes.Status201Created);

    internal static async Task<IResult> GetAsync(
        Guid boardId, HttpContext http, IBoardConfigService boards, CancellationToken cancellationToken) =>
        await boards.BoardAsync(http.User.UserId(), boardId, cancellationToken) is { } board
            ? Results.Ok(board)
            : Results.NotFound();

    internal static async Task<IResult> UpdateAsync(
        Guid boardId, BoardInput input, HttpContext http, IBoardConfigService boards, CancellationToken cancellationToken) =>
        Answer(await boards.UpdateAsync(http.User.UserId(), boardId, input, cancellationToken), StatusCodes.Status200OK);

    internal static async Task<IResult> DeleteAsync(
        Guid boardId, HttpContext http, IBoardConfigService boards, CancellationToken cancellationToken) =>
        Answer(await boards.DeleteAsync(http.User.UserId(), boardId, cancellationToken), StatusCodes.Status200OK);

    internal static IResult Answer(TrackerGate<BoardConfigOutcome> gate, int written) => gate switch
    {
        TrackerGate<BoardConfigOutcome>.Allowed allowed => Answer(allowed.Value, written),
        TrackerGate<BoardConfigOutcome>.Denied =>
            ProblemResults.Forbidden("You do not have permission to configure this project's boards."),
        _ => Results.NotFound(),
    };

    private static IResult Answer(BoardConfigOutcome outcome, int written) => outcome switch
    {
        BoardConfigOutcome.Written stored => Results.Json(stored.View, statusCode: written),
        BoardConfigOutcome.Deleted => Results.NoContent(),
        BoardConfigOutcome.Unprocessable refused => ProblemResults.Unprocessable(refused.Title, refused.Detail),
        BoardConfigOutcome.Stale => ProblemResults.Stale("board"),
        _ => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
    };
}
