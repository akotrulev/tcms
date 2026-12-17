using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/doc-pages</c> (plan 027 Q6): the page a proposal's claim names and the links read back off its blocks. The documentation module
/// is plan 029's, so every test that reaches this client is <c>Awaits-029</c>.
/// </summary>
public sealed class DocPageClient(ApiClient api, string token)
{
    /// <summary>A page titled <paramref name="title"/> holding one paragraph block per entry of <paramref name="paragraphs"/>; the server issues the block ids.</summary>
    public async Task<DocPage> CreateAsync(Guid projectId, string title, IReadOnlyList<string> paragraphs, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(paragraphs);
        var body = new CaseBody()
            .With("title", title)
            .With("blocks", paragraphs.Select(paragraph => new CaseBody().With("blockType", "paragraph").With("text", paragraph)));
        var response = await api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/doc-pages", Method.Post).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST /api/v1/projects/{projectId}/doc-pages {title}: {response.Content}");
        return ApiClient.Deserialize<DocPage>(response);
    }

    public async Task<DocPage> GetAsync(Guid projectId, Guid pageId, CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/doc-pages/{pageId:D}")), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/doc-pages/{pageId}: {response.Content}");
        return ApiClient.Deserialize<DocPage>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
