using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/permissions/{permission}/grantees</c>: who to ask, as the bearer of <paramref name="token"/>.</summary>
public sealed class GranteeClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(string permission, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/permissions/{permission}/grantees");
        if (token.Length > 0)
        {
            request.AddHeader("Authorization", $"Bearer {token}");
        }

        return api.ExecuteAsync(request, cancellationToken);
    }

    public async Task<GranteeList> ListAsync(string permission, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(permission, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/permissions/{permission}/grantees: {response.Content}");
        return ApiClient.Deserialize<GranteeList>(response);
    }
}
