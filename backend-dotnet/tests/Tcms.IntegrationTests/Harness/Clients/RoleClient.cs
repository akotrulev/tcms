using System.Net;
using RestSharp;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/roles</c>: the role catalogue, as the bearer of <paramref name="token"/>.</summary>
public sealed class RoleClient(ApiClient api, string token)
{
    public async Task<IReadOnlyList<RoleDto>> ListAsync(CancellationToken cancellationToken)
    {
        var request = new RestRequest("/api/v1/roles").AddHeader("Authorization", $"Bearer {token}");
        var response = await api.ExecuteAsync(request, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/roles: {response.Content}");
        return ApiClient.Deserialize<List<RoleDto>>(response);
    }
}
