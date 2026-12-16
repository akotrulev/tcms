using RestSharp;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// Requests to paths the contract has no operation at — the container's refusal, not any resource's. Sends
/// <paramref name="token"/> as the bearer when there is one (<c>string.Empty</c> is anonymous).
/// </summary>
public sealed class UnmappedPathClient(ApiClient api, string token)
{
    public Task<RestResponse> GetRawAsync(string path, CancellationToken cancellationToken)
    {
        var request = new RestRequest(path).AddHeader("Accept", "application/json");
        if (token.Length > 0)
        {
            request.AddHeader("Authorization", $"Bearer {token}");
        }

        return api.ExecuteAsync(request, cancellationToken);
    }
}
