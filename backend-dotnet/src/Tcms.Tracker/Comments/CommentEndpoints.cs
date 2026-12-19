using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Comments;

/// <summary><c>/issues/{key}/comments</c> — the Java <c>CommentController</c>.</summary>
public static class CommentEndpoints
{
    private const string Comments = "/issues/{key}/comments";

    public static RouteGroupBuilder MapCommentEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Comments, ListAsync);
        api.MapPost(Comments, AddAsync);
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

    internal static IResult Answer(TrackerGate<CommentWrite> gate) => gate switch
    {
        TrackerGate<CommentWrite>.Allowed { Value: CommentWrite.Created created } => Results.Created((string?)null, created.View),
        TrackerGate<CommentWrite>.Allowed { Value: CommentWrite.Invalid invalid } => ProblemResults.BadRequest(invalid.Errors),
        TrackerGate<CommentWrite>.Denied =>
            ProblemResults.Forbidden("You do not have permission to comment on issues in this project."),
        _ => Results.NotFound(),
    };
}
