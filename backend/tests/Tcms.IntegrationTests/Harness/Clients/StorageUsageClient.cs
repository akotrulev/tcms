using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/storage-usage</c> and <c>/instance</c>, as the bearer of <paramref name="token"/> (plan 035 Q1).</summary>
public sealed class StorageUsageClient(ApiClient api, string token)
{
    private const string Company = "/api/v1/storage-usage";
    private const string Instance = "/api/v1/storage-usage/instance";

    public Task<RestResponse> CompanyRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Company)), cancellationToken);

    public async Task<CompanyStorage> CompanyAsync(CancellationToken cancellationToken)
    {
        var response = await CompanyRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Company}: {response.Content}");
        return ApiClient.Deserialize<CompanyStorage>(response);
    }

    public Task<RestResponse> InstanceRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Instance)), cancellationToken);

    public async Task<SystemStorage> InstanceAsync(CancellationToken cancellationToken)
    {
        var response = await InstanceRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Instance}: {response.Content}");
        return ApiClient.Deserialize<SystemStorage>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
