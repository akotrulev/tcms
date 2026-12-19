using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Documentation.Links;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Documentation.Pages;

/// <summary>
/// A project's documentation pages and the links into their blocks — the Java <c>DocPageController</c>. The gates are the services'
/// (<see cref="ProjectScope"/>): 404, never 403, for a project the caller cannot see, and a 403 that names the action and no
/// permission key.
/// </summary>
public static class DocPageEndpoints
{
    private const string Pages = "/projects/{projectId:guid}/doc-pages";
    private const string Page = Pages + "/{pageId:guid}";
    private const string IdempotencyKey = "Idempotency-Key";

    public static RouteGroupBuilder MapDocPageEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Pages, TreeAsync);
        api.MapPost(Pages, CreateAsync);
        api.MapGet(Pages + "/search", SearchAsync);
        api.MapGet(Page, DetailAsync);
        api.MapPatch(Page, EditAsync);
        api.MapDelete(Page, DeleteAsync);
        api.MapPut(Page + "/status", SetStatusAsync);
        api.MapPost(Page + "/blocks/{blockId:guid}/links", LinkAsync);
        api.MapPatch(Page + "/links/{linkId:guid}", RelabelAsync);
        api.MapDelete(Page + "/links/{linkId:guid}", UnlinkAsync);
        return api;
    }

    /// <summary>A flat list carrying <c>parentId</c>; the client builds the tree.</summary>
    internal static async Task<IResult> TreeAsync(
        Guid projectId, HttpContext http, DocPageService pages, CancellationToken cancellationToken) =>
        await pages.TreeAsync(http.User.UserId(), projectId, cancellationToken) is { } tree
            ? Results.Ok(tree)
            : Results.NotFound();

    /// <summary>An absent <c>q</c> is blank, which matches nothing and answers <c>[]</c>.</summary>
    internal static async Task<IResult> SearchAsync(
        Guid projectId, string? q, HttpContext http, DocPageService pages, CancellationToken cancellationToken) =>
        await pages.SearchAsync(http.User.UserId(), projectId, q ?? string.Empty, cancellationToken) is { } hits
            ? Results.Ok(hits)
            : Results.NotFound();

    internal static async Task<IResult> DetailAsync(
        Guid projectId, Guid pageId, HttpContext http, DocPageService pages, CancellationToken cancellationToken) =>
        await pages.FindAsync(http.User.UserId(), projectId, pageId, cancellationToken) is { } page
            ? Results.Ok(page)
            : Results.NotFound();

    /// <summary>A replayed <c>Idempotency-Key</c> answers 200 with the page it made, and no <c>Location</c>: nothing was created.</summary>
    internal static async Task<IResult> CreateAsync(
        Guid projectId, DocPageBody body, HttpContext http, DocPageWriteService writes, CancellationToken cancellationToken)
    {
        var key = http.Request.Headers[IdempotencyKey].ToString().Trim();
        return await writes.CreateAsync(
            http.User.UserId(), projectId, body, key.Length == 0 ? null : key, cancellationToken) switch
        {
            DocPageWrite.Created created =>
                Results.Created($"/api/v1/projects/{projectId:D}/doc-pages/{created.View.Id:D}", created.View),
            DocPageWrite.Replayed replayed => Results.Ok(replayed.View),
            var refused => Refusal(refused, "create documentation pages in this project"),
        };
    }

    /// <summary>
    /// <c>If-Match</c> carries the <c>lockVersion</c> the client read; without one the write is last-write-wins. A header that is
    /// not a number is a 400, not a 409, which would send the client into a reload that cannot succeed.
    /// </summary>
    internal static async Task<IResult> EditAsync(
        Guid projectId, Guid pageId, DocPageBody body, HttpContext http, DocPageWriteService writes, CancellationToken cancellationToken)
    {
        if (!IfMatch.TryParse(http.Request.Headers.IfMatch.ToString(), out var expected))
        {
            return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["If-Match"] = ["Send the page's lockVersion as the If-Match header, or omit the header."],
            });
        }

        return await writes.EditAsync(http.User.UserId(), projectId, pageId, body, expected, cancellationToken) switch
        {
            DocPageWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "edit documentation pages in this project"),
        };
    }

    /// <summary>Publishes, unpublishes or archives: <c>doc:publish</c>, a different key from the other writes'.</summary>
    internal static async Task<IResult> SetStatusAsync(
        Guid projectId,
        Guid pageId,
        DocPageStatusBody body,
        HttpContext http,
        DocPageWriteService writes,
        CancellationToken cancellationToken) =>
        await writes.SetStatusAsync(http.User.UserId(), projectId, pageId, body, cancellationToken) switch
        {
            DocPageWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "publish documentation pages in this project"),
        };

    internal static async Task<IResult> DeleteAsync(
        Guid projectId, Guid pageId, HttpContext http, DocPageWriteService writes, CancellationToken cancellationToken) =>
        await writes.DeleteAsync(http.User.UserId(), projectId, pageId, cancellationToken) switch
        {
            DocPageWrite.Deleted => Results.NoContent(),
            var refused => Refusal(refused, "delete documentation pages in this project"),
        };

    /// <summary>201 for a new link, 200 when the source was already linked to the block.</summary>
    internal static async Task<IResult> LinkAsync(
        Guid projectId,
        Guid pageId,
        Guid blockId,
        BlockLinkBody body,
        HttpContext http,
        BlockLinkService links,
        CancellationToken cancellationToken) =>
        await links.LinkAsync(http.User.UserId(), projectId, pageId, blockId, body, cancellationToken) switch
        {
            LinkWrite<BlockLink>.Created created => Results.Json(created.View, statusCode: StatusCodes.Status201Created),
            LinkWrite<BlockLink>.Existing existing => Results.Ok(existing.View),
            var refused => LinkResults.Refusal(refused, "link test cases to documentation in this project"),
        };

    /// <summary>Corrects what a link claims, in place.</summary>
    internal static async Task<IResult> RelabelAsync(
        Guid projectId,
        Guid pageId,
        Guid linkId,
        LinkRelabelBody body,
        HttpContext http,
        BlockLinkService links,
        CancellationToken cancellationToken) =>
        await links.RelabelAsync(http.User.UserId(), projectId, pageId, linkId, body, cancellationToken) switch
        {
            LinkWrite<BlockLink>.Relabelled done => Results.Ok(done.View),
            var refused => LinkResults.Refusal(refused, "change what a documentation link claims in this project"),
        };

    internal static async Task<IResult> UnlinkAsync(
        Guid projectId, Guid pageId, Guid linkId, HttpContext http, BlockLinkService links, CancellationToken cancellationToken) =>
        await links.UnlinkAsync(http.User.UserId(), projectId, pageId, linkId, cancellationToken) switch
        {
            LinkWrite<BlockLink>.Deleted => Results.NoContent(),
            var refused => LinkResults.Refusal(refused, "unlink test cases from documentation in this project"),
        };

    /// <summary>The failure half of every page write. A success reaching it is a call site that routed wrongly.</summary>
    internal static IResult Refusal(DocPageWrite outcome, string action) => outcome switch
    {
        DocPageWrite.NotFound => Results.NotFound(),
        DocPageWrite.Forbidden => ProblemResults.Forbidden($"You do not have permission to {action}."),
        DocPageWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        DocPageWrite.Stale => ProblemResults.Stale("page"),
        DocPageWrite.WouldBreak { ChildPages: > 0 } refused => ProblemResults.Conflict(
            "Page is not empty",
            $"This page has {refused.ChildPages} {(refused.ChildPages == 1 ? "child page" : "child pages")}. Move or delete them first."),
        DocPageWrite.WouldBreak refused => ProblemResults.Conflict(
            "Something still links here",
            $"{refused.Links} {(refused.Links == 1 ? "link points" : "links point")} at content you are removing, and deleting it "
            + "would break them silently. Remove the links first, or archive the page instead — an archived page keeps its links "
            + "resolvable."),
        _ => throw new InvalidOperationException($"A {outcome.Name} page write was mapped as a problem."),
    };
}
