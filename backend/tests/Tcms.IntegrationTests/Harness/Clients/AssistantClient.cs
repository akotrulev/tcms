using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/me/assistants</c>: the credentials the bearer of <paramref name="token"/> issued for themselves.</summary>
public sealed class AssistantClient(ApiClient api, string token)
{
    public Task<RestResponse> ConnectRawAsync(AssistantInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/me/assistants", Method.Post).AddJsonBody(input)), cancellationToken);

    public async Task<IssuedAssistant> ConnectAsync(AssistantInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await ConnectRawAsync(input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/me/assistants '{input.Name}': {response.Content}");
        return ApiClient.Deserialize<IssuedAssistant>(response);
    }

    public Task<RestResponse> ListRawAsync(CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/me/assistants")), cancellationToken);

    public async Task<IReadOnlyList<Assistant>> ListAsync(CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/me/assistants: {response.Content}");
        return ApiClient.Deserialize<List<Assistant>>(response);
    }

    public Task<RestResponse> RevokeRawAsync(Guid assistantId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/me/assistants/{assistantId:D}", Method.Delete)), cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
