using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Documentation.Links;

/// <summary>
/// A case's links to code and to documents elsewhere — the Java <c>ExternalLinkController</c>. No <c>GET</c>: the links are served on
/// the case itself. So a 201 carries no <c>Location</c>.
/// </summary>
public static class ExternalLinkEndpoints
{
    private const string Links = "/projects/{projectId:guid}/cases/{caseId:guid}/external-links";
    private const string Link = Links + "/{linkId:guid}";
    private const string Action = "edit test cases in this project";

    public static RouteGroupBuilder MapExternalLinkEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost(Links, LinkAsync);
        api.MapPatch(Link, RelabelAsync);
        api.MapDelete(Link, UnlinkAsync);
        return api;
    }

    /// <summary>201 for a new link, 200 when the identical target was already linked.</summary>
    internal static async Task<IResult> LinkAsync(
        Guid projectId, Guid caseId, ExternalLinkBody body, HttpContext http, ExternalLinkService links, CancellationToken cancellationToken) =>
        await links.LinkAsync(http.User.UserId(), projectId, caseId, body, cancellationToken) switch
        {
            LinkWrite<ExternalLink>.Created created => Results.Json(created.View, statusCode: StatusCodes.Status201Created),
            LinkWrite<ExternalLink>.Existing existing => Results.Ok(existing.View),
            var refused => LinkResults.Refusal(refused, Action),
        };

    internal static async Task<IResult> RelabelAsync(
        Guid projectId,
        Guid caseId,
        Guid linkId,
        LinkRelabelBody body,
        HttpContext http,
        ExternalLinkService links,
        CancellationToken cancellationToken) =>
        await links.RelabelAsync(http.User.UserId(), projectId, caseId, linkId, body, cancellationToken) switch
        {
            LinkWrite<ExternalLink>.Relabelled done => Results.Ok(done.View),
            var refused => LinkResults.Refusal(refused, Action),
        };

    internal static async Task<IResult> UnlinkAsync(
        Guid projectId, Guid caseId, Guid linkId, HttpContext http, ExternalLinkService links, CancellationToken cancellationToken) =>
        await links.UnlinkAsync(http.User.UserId(), projectId, caseId, linkId, cancellationToken) switch
        {
            LinkWrite<ExternalLink>.Deleted => Results.NoContent(),
            var refused => LinkResults.Refusal(refused, Action),
        };
}
