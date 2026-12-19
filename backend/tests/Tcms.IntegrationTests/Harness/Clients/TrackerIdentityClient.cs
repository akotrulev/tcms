using RestSharp;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/me/tracker-identities</c>: the caller's own tracker connections, raw (plan 029 Q3).</summary>
public sealed class TrackerIdentityClient(ApiClient api, string token)
{
    private const string Identities = "/api/v1/me/tracker-identities";

    public Task<RestResponse> ListRawAsync(CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Identities), cancellationToken);

    public Task<RestResponse> ConnectRawAsync(CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return SendAsync(new RestRequest(Identities, Method.Post).AddStringBody(body.ToJson(), ContentType.Json), cancellationToken);
    }

    public Task<RestResponse> DisconnectRawAsync(Guid identityId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Identities}/{identityId:D}", Method.Delete), cancellationToken);

    public Task<RestResponse> TestRawAsync(Guid identityId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Identities}/{identityId:D}/test", Method.Post), cancellationToken);

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
}
