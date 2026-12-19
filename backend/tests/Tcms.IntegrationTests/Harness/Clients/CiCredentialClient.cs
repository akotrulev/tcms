using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/projects/{projectId}/ci-credentials</c>, as the bearer of <paramref name="token"/>.</summary>
public sealed class CiCredentialClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Path(projectId))), cancellationToken);

    public async Task<IReadOnlyList<Tcms.Http.Contract.CiCredential>> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Path(projectId)}: {response.Content}");
        return ApiClient.Deserialize<List<Tcms.Http.Contract.CiCredential>>(response);
    }

    public Task<RestResponse> CreateRawAsync(Guid projectId, CiCredentialInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Path(projectId), Method.Post).AddJsonBody(input)), cancellationToken);

    public async Task<IssuedCiCredential> CreateAsync(
        Guid projectId, CiCredentialInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await CreateRawAsync(projectId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST {Path(projectId)} '{input.Name}': {response.Content}");
        return ApiClient.Deserialize<IssuedCiCredential>(response);
    }

    public Task<RestResponse> RevokeRawAsync(Guid projectId, Guid tokenId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"{Path(projectId)}/{tokenId:D}", Method.Delete)), cancellationToken);

    private static string Path(Guid projectId) => $"/api/v1/projects/{projectId:D}/ci-credentials";

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
