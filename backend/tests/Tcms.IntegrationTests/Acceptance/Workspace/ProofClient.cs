using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Workspace;

/// <summary>
/// <c>getReleaseProof</c> and <c>getReleaseChanges</c> as the bearer of <paramref name="token"/> (<c>string.Empty</c> for
/// nobody). A raw call answers whatever the server said; a typed one expects <c>200</c>.
/// </summary>
public sealed class ProofClient(ApiClient api, string token)
{
    public Task<RestResponse> ProofRawAsync(Guid releaseId, CancellationToken cancellationToken) =>
        GetAsync($"/api/v1/releases/{releaseId:D}/proof", cancellationToken);

    public Task<RestResponse> ChangesRawAsync(Guid releaseId, CancellationToken cancellationToken) =>
        GetAsync($"/api/v1/releases/{releaseId:D}/changes", cancellationToken);

    public async Task<ReleaseProof> ProofAsync(Guid releaseId, CancellationToken cancellationToken) =>
        Read<ReleaseProof>(await ProofRawAsync(releaseId, cancellationToken));

    public async Task<ReleaseChanges> ChangesAsync(Guid releaseId, CancellationToken cancellationToken) =>
        Read<ReleaseChanges>(await ChangesRawAsync(releaseId, cancellationToken));

    private static T Read<T>(RestResponse response)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        return ApiClient.Deserialize<T>(response);
    }

    private Task<RestResponse> GetAsync(string path, CancellationToken cancellationToken)
    {
        var request = new RestRequest(path);
        return api.ExecuteAsync(
            token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
    }
}
