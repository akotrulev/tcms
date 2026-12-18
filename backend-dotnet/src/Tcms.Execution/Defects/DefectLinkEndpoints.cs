using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Execution.Runs;
using Tcms.Http;

namespace Tcms.Execution.Defects;

/// <summary>
/// A result's links out to defects — the Java <c>DefectLinkController</c>. No <c>GET</c>: the links are served on the
/// execution. No <c>Location</c> on the 201 for the same reason.
/// </summary>
public static class DefectLinkEndpoints
{
    private const string Route = "/projects/{projectId:guid}/runs/{runId:guid}/executions/{executionId:guid}/defects";

    public static RouteGroupBuilder MapDefectLinkEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost(Route, LinkAsync);
        api.MapDelete(Route + "/{linkId:guid}", UnlinkAsync);
        return api;
    }

    internal static async Task<IResult> LinkAsync(
        Guid projectId,
        Guid runId,
        Guid executionId,
        DefectLinkBody body,
        HttpContext http,
        DefectLinkService links,
        CancellationToken cancellationToken) =>
        await links.LinkAsync(http.User.UserId(), projectId, runId, executionId, body, cancellationToken) switch
        {
            DefectLinkWrite.Linked { Created: true } linked => Results.Json(linked.View, statusCode: StatusCodes.Status201Created),
            DefectLinkWrite.Linked linked => Results.Ok(linked.View),
            DefectLinkWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to link defects in this project."),
            var refused => Refusal(refused),
        };

    internal static async Task<IResult> UnlinkAsync(
        Guid projectId,
        Guid runId,
        Guid executionId,
        Guid linkId,
        HttpContext http,
        DefectLinkService links,
        CancellationToken cancellationToken) =>
        await links.UnlinkAsync(http.User.UserId(), projectId, runId, executionId, linkId, cancellationToken) switch
        {
            DefectLinkWrite.Unlinked => Results.NoContent(),
            DefectLinkWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to unlink defects in this project."),
            var refused => Refusal(refused),
        };

    /// <summary>The failures both writes word the same way. A success reaching it is a call site that routed wrongly.</summary>
    internal static IResult Refusal(DefectLinkWrite outcome) => outcome switch
    {
        DefectLinkWrite.NotFound => Results.NotFound(),
        DefectLinkWrite.Invalid invalid => ProblemResults.BadRequest(
            "That link cannot be saved", "Check the highlighted fields.", invalid.Errors),
        DefectLinkWrite.RunClosed => ProblemResults.Conflict("This run cannot change that way", RunLifecycle.ClosedMessage),
        _ => throw new InvalidOperationException($"A {outcome.Name} defect link write was mapped as a problem."),
    };
}
