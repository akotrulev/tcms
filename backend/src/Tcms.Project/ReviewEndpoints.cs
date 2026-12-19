using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Project;

/// <summary>
/// <c>/projects/{projectId}/reviews</c> — the Java <c>ReviewController</c>: a subject's reviews, a peer verdict, a comment and
/// its resolution, a reviewer asked and withdrawn. A 403 says what the caller cannot do in their words and never names the
/// key; commenting is a different tier, so it has its own sentence.
/// </summary>
public static class ReviewEndpoints
{
    internal const string ForbiddenReview = "You do not have permission to review this project's work.";
    internal const string ForbiddenComment = "You do not have permission to comment on this project's work.";
    private const string Reviews = "/projects/{projectId:guid}/reviews";
    private const string Review = Reviews + "/{reviewId:guid}";

    public static RouteGroupBuilder MapReviewEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Reviews, ListAsync);
        api.MapPost(Review + "/participations", ParticipateAsync);
        api.MapPost(Review + "/comments", CommentAsync);
        api.MapPut(Review + "/comments/{commentId:guid}/resolution", ResolveAsync);
        api.MapPost(Review + "/assignees", AssignAsync);
        api.MapDelete(Review + "/assignees/{assignmentId:guid}", UnassignAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, string? subjectType, Guid subjectId, HttpContext http, ReviewService reviews,
        CancellationToken cancellationToken)
    {
        if (!ReviewSubjectTypes.TryParse(subjectType, out var parsed))
        {
            return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>
            {
                ["subjectType"] = ["Choose a subject type: CASE, SUITE or PLAN."],
            });
        }

        return await reviews.FindForSubjectAsync(http.User.UserId(), projectId, parsed, subjectId, cancellationToken) is { } views
            ? Results.Ok(views)
            : Results.NotFound();
    }

    internal static async Task<IResult> ParticipateAsync(
        Guid projectId, Guid reviewId, ReviewParticipationBody? body, HttpContext http, ReviewService reviews,
        CancellationToken cancellationToken) =>
        Render(
            await reviews.RecordAsync(http.User.UserId(), projectId, reviewId, body, cancellationToken),
            StatusCodes.Status201Created,
            ForbiddenReview);

    internal static async Task<IResult> CommentAsync(
        Guid projectId, Guid reviewId, ReviewCommentBody? body, HttpContext http, ReviewService reviews,
        CancellationToken cancellationToken) =>
        Render(
            await reviews.CommentAsync(http.User.UserId(), projectId, reviewId, body, cancellationToken),
            StatusCodes.Status201Created,
            ForbiddenComment);

    internal static async Task<IResult> ResolveAsync(
        Guid projectId, Guid reviewId, Guid commentId, ReviewCommentResolutionBody? body, HttpContext http,
        ReviewService reviews, CancellationToken cancellationToken) =>
        Render(
            await reviews.ResolveCommentAsync(http.User.UserId(), projectId, reviewId, commentId, body, cancellationToken),
            StatusCodes.Status200OK,
            ForbiddenReview);

    internal static async Task<IResult> AssignAsync(
        Guid projectId, Guid reviewId, ReviewAssignmentBody? body, HttpContext http, ReviewService reviews,
        CancellationToken cancellationToken) =>
        Render(
            await reviews.AssignAsync(http.User.UserId(), projectId, reviewId, body, cancellationToken),
            StatusCodes.Status201Created,
            ForbiddenReview);

    internal static async Task<IResult> UnassignAsync(
        Guid projectId, Guid reviewId, Guid assignmentId, HttpContext http, ReviewService reviews,
        CancellationToken cancellationToken) =>
        Render(
            await reviews.UnassignAsync(http.User.UserId(), projectId, reviewId, assignmentId, cancellationToken),
            StatusCodes.Status200OK,
            ForbiddenReview);

    /// <param name="success">201 where the write added a row the trail shows, 200 where it changed or removed one.</param>
    internal static IResult Render(ReviewWrite outcome, int success, string forbiddenDetail) => outcome switch
    {
        ReviewWrite.Recorded recorded => Results.Json(recorded.View, statusCode: success),
        ReviewWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        ReviewWrite.Closed closed => ProblemResults.Conflict("Review closed", closed.Message),
        ReviewWrite.Forbidden => ProblemResults.Forbidden(forbiddenDetail),
        ReviewWrite.NotFound => Results.NotFound(),
        _ => throw new InvalidOperationException($"Unmapped review outcome {outcome.GetType().Name}."),
    };
}
