using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/doc-pages</c>: the page tree, search, one page, its writes, and the links its blocks carry (plan 029
/// Q1; a proposal's claim names a page too, plan 027 Q6). Attachments are <see cref="DocPageAttachmentClient"/>'s.
/// </summary>
public sealed class DocPageClient(ApiClient api, string token)
{
    /// <summary>A page titled <paramref name="title"/> holding one paragraph block per entry of <paramref name="paragraphs"/>; the server issues the block ids.</summary>
    public Task<DocPage> CreateAsync(Guid projectId, string title, IReadOnlyList<string> paragraphs, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(paragraphs);
        var blocks = paragraphs.Select(paragraph => DocPageBodies.Paragraph(null, paragraph)).ToArray();
        return CreateAsync(projectId, DocPageBodies.WithBlocks(title, blocks), cancellationToken);
    }

    public Task<RestResponse> CreateRawAsync(Guid projectId, CaseBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest(Pages(projectId), Method.Post).AddStringBody(body.ToJson(), ContentType.Json);
        return SendAsync(idempotencyKey is null ? request : request.AddHeader("Idempotency-Key", idempotencyKey), cancellationToken);
    }

    /// <summary>Creates the page; the create must answer <c>201</c>.</summary>
    public async Task<DocPage> CreateAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await CreateRawAsync(projectId, body, null, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST /api/v1/projects/{projectId}/doc-pages: {response.Content}");
        return ApiClient.Deserialize<DocPage>(response);
    }

    public Task<RestResponse> TreeRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Pages(projectId)), cancellationToken);

    public async Task<IReadOnlyList<DocPageSummary>> TreeAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await TreeRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/doc-pages: {response.Content}");
        return ApiClient.Deserialize<List<DocPageSummary>>(response);
    }

    public Task<RestResponse> SearchRawAsync(Guid projectId, string q, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Pages(projectId)}/search").AddQueryParameter("q", q), cancellationToken);

    public async Task<IReadOnlyList<DocPageSearchHit>> SearchAsync(Guid projectId, string q, CancellationToken cancellationToken)
    {
        var response = await SearchRawAsync(projectId, q, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET …/doc-pages/search?q={q}: {response.Content}");
        return ApiClient.Deserialize<List<DocPageSearchHit>>(response);
    }

    public Task<RestResponse> GetRawAsync(Guid projectId, Guid pageId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Page(projectId, pageId)), cancellationToken);

    public async Task<DocPage> GetAsync(Guid projectId, Guid pageId, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(projectId, pageId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/doc-pages/{pageId}: {response.Content}");
        return ApiClient.Deserialize<DocPage>(response);
    }

    /// <summary><c>PATCH</c> with <paramref name="ifMatch"/> as the header's text when there is one.</summary>
    public Task<RestResponse> EditRawAsync(Guid projectId, Guid pageId, CaseBody body, string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest(Page(projectId, pageId), Method.Patch).AddStringBody(body.ToJson(), ContentType.Json);
        return SendAsync(ifMatch is null ? request : request.AddHeader("If-Match", ifMatch), cancellationToken);
    }

    /// <summary>Saves the page with no <c>If-Match</c>; the save must answer <c>200</c>.</summary>
    public async Task<DocPage> EditAsync(Guid projectId, Guid pageId, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await EditRawAsync(projectId, pageId, body, null, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PATCH …/doc-pages/{pageId}: {response.Content}");
        return ApiClient.Deserialize<DocPage>(response);
    }

    public Task<RestResponse> SetStatusRawAsync(Guid projectId, Guid pageId, string status, CancellationToken cancellationToken) =>
        SendAsync(
            new RestRequest($"{Page(projectId, pageId)}/status", Method.Put).AddStringBody(DocPageBodies.Status(status).ToJson(), ContentType.Json),
            cancellationToken);

    /// <summary>Moves the page to <paramref name="status"/>; the move must answer <c>200</c>.</summary>
    public async Task<DocPage> SetStatusAsync(Guid projectId, Guid pageId, string status, CancellationToken cancellationToken)
    {
        var response = await SetStatusRawAsync(projectId, pageId, status, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT …/doc-pages/{pageId}/status {status}: {response.Content}");
        return ApiClient.Deserialize<DocPage>(response);
    }

    public Task<RestResponse> DeleteRawAsync(Guid projectId, Guid pageId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Page(projectId, pageId), Method.Delete), cancellationToken);

    public Task<RestResponse> LinkRawAsync(Guid projectId, Guid pageId, Guid blockId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return SendAsync(
            new RestRequest($"{Page(projectId, pageId)}/blocks/{blockId:D}/links", Method.Post).AddStringBody(body.ToJson(), ContentType.Json),
            cancellationToken);
    }

    /// <summary>Links a case to the block; a new link must answer <c>201</c>.</summary>
    public async Task<BlockLink> LinkAsync(Guid projectId, Guid pageId, Guid blockId, Guid caseId, CancellationToken cancellationToken)
    {
        var response = await LinkRawAsync(projectId, pageId, blockId, DocPageBodies.CaseLink(caseId), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST …/blocks/{blockId}/links: {response.Content}");
        return ApiClient.Deserialize<BlockLink>(response);
    }

    public Task<RestResponse> RelabelRawAsync(Guid projectId, Guid pageId, Guid linkId, string relationship, CancellationToken cancellationToken) =>
        SendAsync(
            new RestRequest($"{Page(projectId, pageId)}/links/{linkId:D}", Method.Patch)
                .AddStringBody(DocPageBodies.Relationship(relationship).ToJson(), ContentType.Json),
            cancellationToken);

    public Task<RestResponse> UnlinkRawAsync(Guid projectId, Guid pageId, Guid linkId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Page(projectId, pageId)}/links/{linkId:D}", Method.Delete), cancellationToken);

    private static string Pages(Guid projectId) => $"/api/v1/projects/{projectId:D}/doc-pages";

    private static string Page(Guid projectId, Guid pageId) => $"{Pages(projectId)}/{pageId:D}";

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
}
