using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.DocLinks;

/// <summary>
/// <c>GET /issues/{key}/doc-links</c> — the Java <c>DocLinkController</c>. Read-only: the link is written by documentation, which
/// owns <c>doc_link</c>.
/// </summary>
public static class DocLinkEndpoints
{
    public static RouteGroupBuilder MapDocLinkEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/issues/{key}/doc-links", ListAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        string key, HttpContext http, DocLinkService links, CancellationToken cancellationToken) =>
        await links.ListAsync(http.User.UserId(), key, cancellationToken) is { } rows ? Results.Ok(rows) : Results.NotFound();
}
