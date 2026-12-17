using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>GET /api/v1/projects/{projectId}/dashboard</c>: the project's landing page (plan 027 Q7). Plan 027 B8 ports it.</summary>
public sealed class DashboardClient(ApiClient api, string token)
{
    public Task<RestResponse> ReadRawAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/dashboard");
        return api.ExecuteAsync(token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
    }

    /// <summary>The 200 response itself, for a test that reads the served names as well as the typed body.</summary>
    public async Task<RestResponse> ReadServedAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await ReadRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/dashboard: {response.Content}");
        return response;
    }

    public async Task<RepositoryDashboard> ReadAsync(Guid projectId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ReadRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/projects/{projectId}/dashboard: {response.Content}");
        return ApiClient.Deserialize<RepositoryDashboard>(response);
    }
}
