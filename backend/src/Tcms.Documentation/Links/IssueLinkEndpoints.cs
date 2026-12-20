using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Documentation.Links;

/// <summary>
/// A case's links to tracker issues — the Java <c>IssueLinkController</c>. It has a <c>GET</c> where the external links have none: the
/// client needs the ids at once, to fetch each viewer's own preview. No <c>Location</c> on the 201: no link is read by its id.
/// </summary>
public static class IssueLinkEndpoints
{
    private const string Links = "/projects/{projectId:guid}/cases/{caseId:guid}/issue-links";
    private const string Link = Links + "/{linkId:guid}";

    public static RouteGroupBuilder MapIssueLinkEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Links, ListAsync);
        api.MapPost(Links, LinkAsync);
        api.MapDelete(Link, UnlinkAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, Guid caseId, HttpContext http, IssueLinkService links, CancellationToken cancellationToken)
    {
        var (refused, rows) = await links.ListAsync(http.User.UserId(), projectId, caseId, cancellationToken);
        return refused switch
        {
            null => Results.Ok(rows),
            LinkWrite<IssueLink>.Forbidden => ProblemResults.Forbidden(
                "You do not have permission to read this project's test cases.", "project:read", ProblemScope.PROJECT),
            _ => Results.NotFound(),
        };
    }

    internal static async Task<IResult> LinkAsync(
        Guid projectId, Guid caseId, IssueLinkBody body, HttpContext http, IssueLinkService links, CancellationToken cancellationToken) =>
        await links.LinkAsync(http.User.UserId(), projectId, caseId, body, cancellationToken) switch
        {
            LinkWrite<IssueLink>.Created created => Results.Json(created.View, statusCode: StatusCodes.Status201Created),
            var refused => Refusal(refused),
        };

    internal static async Task<IResult> UnlinkAsync(
        Guid projectId, Guid caseId, Guid linkId, HttpContext http, IssueLinkService links, CancellationToken cancellationToken) =>
        await links.UnlinkAsync(http.User.UserId(), projectId, caseId, linkId, cancellationToken) switch
        {
            LinkWrite<IssueLink>.Deleted => Results.NoContent(),
            var refused => Refusal(refused),
        };

    /// <summary>The 403 carries <c>permission</c> and <c>scope</c>, as the Java's does for this resource alone.</summary>
    internal static IResult Refusal(LinkWrite<IssueLink> outcome) => outcome switch
    {
        LinkWrite<IssueLink>.NotFound => Results.NotFound(),
        LinkWrite<IssueLink>.Forbidden => ProblemResults.Forbidden(
            "You do not have permission to edit test cases in this project.", "project:contribute", ProblemScope.PROJECT),
        LinkWrite<IssueLink>.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        LinkWrite<IssueLink>.Duplicate => ProblemResults.Conflict("Already linked", "This issue is already linked to this case."),
        _ => throw new InvalidOperationException($"A {outcome.Name} link write was mapped as a problem."),
    };
}
