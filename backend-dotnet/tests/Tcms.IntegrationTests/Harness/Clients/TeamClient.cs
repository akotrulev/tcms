using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/teams</c>: the org chart, as the bearer of <paramref name="token"/>.</summary>
public sealed class TeamClient(ApiClient api, string token)
{
    public async Task<IReadOnlyList<Team>> ListAsync(CancellationToken cancellationToken)
    {
        var request = new RestRequest("/api/v1/teams").AddHeader("Authorization", $"Bearer {token}");
        var response = await api.ExecuteAsync(request, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/teams: {response.Content}");
        return ApiClient.Deserialize<List<Team>>(response);
    }
}
