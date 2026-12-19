using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>GET /api/v1/projects/{projectId}/tags</c>: the tags in use and how many live cases carry each (plan 027 Q2). Plan 027 B3 ports it.</summary>
public sealed class TagClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/tags");
        return api.ExecuteAsync(token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
    }

    public async Task<IReadOnlyList<TagUsage>> ListAsync(Guid projectId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/projects/{projectId}/tags: {response.Content}");
        return ApiClient.Deserialize<List<TagUsage>>(response);
    }
}
