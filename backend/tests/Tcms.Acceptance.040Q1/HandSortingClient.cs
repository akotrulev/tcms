using RestSharp;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary><c>POST /api/v1/issues/{key}/sorting/confirm</c> as the bearer of <paramref name="token"/>.</summary>
public sealed class HandSortingClient(ApiClient api, string token)
{
    public Task<RestResponse> ConfirmRawAsync(string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            new RestRequest($"/api/v1/issues/{key}/sorting/confirm", Method.Post).AddHeader("Authorization", $"Bearer {token}"),
            cancellationToken);
}
