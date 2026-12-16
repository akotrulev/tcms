using System.Net;
using RestSharp;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/actuator/health</c>, the container's probe: anonymous on both backends.</summary>
public sealed class HealthClient(ApiClient api)
{
    public Task<RestResponse> GetRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(new RestRequest("/actuator/health"), cancellationToken);

    public async Task<HealthReportDto> GetAsync(HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /actuator/health: {response.Content}");
        return ApiClient.Deserialize<HealthReportDto>(response);
    }
}
