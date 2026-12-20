using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Comments;

/// <summary><c>/issues/{key}/comments</c> — the Java <c>CommentController</c>.</summary>
public static class CommentEndpoints
{
    private const string Comments = "/issues/{key}/comments";
    private const string Comment = Comments + "/{commentId:guid}";

    public static RouteGroupBuilder MapCommentEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Comments, ListAsync);
        api.MapPost(Comments, AddAsync);
        api.MapPatch(Comment, EditAsync);
        api.MapDelete(Comment, DeleteAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        string key, HttpContext http, CommentService comments, CancellationToken cancellationToken) =>
        await comments.ListAsync(http.User.UserId(), key, cancellationToken) is { } thread
            ? Results.Ok(thread)
            : Results.NotFound();

    internal static async Task<IResult> AddAsync(
        string key, CommentBody? body, HttpContext http, CommentService comments, CancellationToken cancellationToken) =>
        Answer(await comments.AddAsync(http.User.UserId(), key, body?.Body, cancellationToken));

    internal static async Task<IResult> EditAsync(
        string key, Guid commentId, CommentBody? body, HttpContext http, CommentService comments,
        CancellationToken cancellationToken) =>
        Answer(await comments.EditAsync(http.User.UserId(), key, commentId, body?.Body, cancellationToken));

    internal static async Task<IResult> DeleteAsync(
        string key, Guid commentId, HttpContext http, CommentService comments, CancellationToken cancellationToken) =>
        Answer(await comments.DeleteAsync(http.User.UserId(), key, commentId, cancellationToken));

    internal static IResult Answer(TrackerGate<CommentWrite> gate) => gate switch
    {
        TrackerGate<CommentWrite>.Allowed { Value: CommentWrite.Created created } => Results.Created((string?)null, created.View),
        TrackerGate<CommentWrite>.Allowed { Value: CommentWrite.Updated updated } => Results.Ok(updated.View),
        TrackerGate<CommentWrite>.Allowed { Value: CommentWrite.Deleted } => Results.NoContent(),
        TrackerGate<CommentWrite>.Allowed { Value: CommentWrite.Invalid invalid } => ProblemResults.BadRequest(invalid.Errors),
        TrackerGate<CommentWrite>.Allowed { Value: CommentWrite.NotTheAuthor } =>
            ProblemResults.Forbidden("Only the person who wrote a comment can edit it."),
        TrackerGate<CommentWrite>.Allowed { Value: CommentWrite.MayNotDelete } =>
            ProblemResults.Forbidden("You do not have permission to delete this comment."),
        TrackerGate<CommentWrite>.Denied =>
            ProblemResults.Forbidden("You do not have permission to comment on issues in this project."),
        _ => Results.NotFound(),
    };
}
