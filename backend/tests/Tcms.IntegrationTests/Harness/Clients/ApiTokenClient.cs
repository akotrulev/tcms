using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/api-tokens</c>: issuing, listing and revoking API tokens, as the bearer of <paramref name="token"/>.</summary>
public sealed class ApiTokenClient(ApiClient api, string token)
{
    public Task<RestResponse> IssueRawAsync(ApiTokenInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/api-tokens", Method.Post).AddJsonBody(input)), cancellationToken);

    /// <summary>The issue endpoint with a body as written, for a body no <see cref="ApiTokenInput"/> can express.</summary>
    public Task<RestResponse> IssueRawAsync(string jsonBody, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest("/api/v1/api-tokens", Method.Post).AddStringBody(jsonBody, ContentType.Json)),
            cancellationToken);

    public async Task<IssuedApiToken> IssueAsync(ApiTokenInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await IssueRawAsync(input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/api-tokens '{input.Name}': {response.Content}");
        return ApiClient.Deserialize<IssuedApiToken>(response);
    }

    /// <summary>
    /// Issues a CI job's token — Automation Service, no expiry, on <paramref name="projectId"/> or unscoped — under a
    /// fresh name, as an operator does through the API, and expects <c>201</c>.
    /// </summary>
    public Task<IssuedApiToken> IssueForCiAsync(Guid? projectId, CancellationToken cancellationToken) =>
        IssueAsync(
            new ApiTokenInput(null, $"CI {Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8))}", projectId, RoleIds.AutomationService),
            HttpStatusCode.Created,
            cancellationToken);

    public Task<RestResponse> ListRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/api-tokens")), cancellationToken);

    /// <summary>Every token of the caller's company, revoked ones included.</summary>
    public async Task<IReadOnlyList<ApiToken>> ListAsync(CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/api-tokens: {response.Content}");
        return ApiClient.Deserialize<List<ApiToken>>(response);
    }

    public Task<RestResponse> RevokeRawAsync(Guid tokenId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/api-tokens/{tokenId:D}", Method.Delete)), cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
