using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>
/// <c>getAiShare</c>, <c>writeDigest</c> and the digests <c>getActivity</c> serves, as the bearer of <paramref name="token"/>
/// (<c>string.Empty</c> for anonymous).
/// </summary>
public sealed class ShareClient(ApiClient api, string token)
{
    public Task<RestResponse> AiShareRawAsync(Guid? projectId, CancellationToken cancellationToken)
    {
        var request = new RestRequest("/api/v1/home/ai-share");
        if (projectId is { } id)
        {
            request.AddQueryParameter("projectId", id.ToString("D"));
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<AiShare> AiShareAsync(Guid? projectId, CancellationToken cancellationToken)
    {
        var response = await AiShareRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/home/ai-share: {response.Content}");
        return ApiClient.Deserialize<AiShare>(response);
    }

    public Task<RestResponse> WriteDigestRawAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/digest", Method.Put)
            .AddStringBody(body.ToJson(), ContentType.Json);
        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<Digest> WriteDigestAsync(
        Guid projectId, CaseBody body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await WriteDigestRawAsync(projectId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT /api/v1/projects/{projectId}/digest: {response.Content}");
        return ApiClient.Deserialize<Digest>(response);
    }

    public async Task<IReadOnlyList<Digest>> DigestsAsync(CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(Authorized(new RestRequest("/api/v1/home/activity")), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/home/activity: {response.Content}");
        return ApiClient.Deserialize<HomeActivity>(response).Digests;
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
