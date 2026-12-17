using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/org-chart</c>, read as the bearer of <paramref name="token"/>.</summary>
public sealed class OrgChartClient(ApiClient api, string token)
{
    public Task<RestResponse> GetRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/org-chart")), cancellationToken);

    /// <summary>The chart this reader is served, with the raw body it came in, and expects <c>200</c>.</summary>
    public async Task<OrgChartView> GetAsync(CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/org-chart: {response.Content}");
        return new OrgChartView(ApiClient.Deserialize<OrgChart>(response), response.Content ?? string.Empty);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
