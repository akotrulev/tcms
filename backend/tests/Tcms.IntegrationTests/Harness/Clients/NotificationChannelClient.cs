using RestSharp;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/projects/{projectId}/notification-channels</c> and a channel's deliveries, raw (plan 029 Q3).</summary>
public sealed class NotificationChannelClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Channels(projectId)), cancellationToken);

    public Task<RestResponse> GetRawAsync(Guid projectId, Guid channelId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Channels(projectId)}/{channelId:D}"), cancellationToken);

    public Task<RestResponse> CreateRawAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return SendAsync(new RestRequest(Channels(projectId), Method.Post).AddStringBody(body.ToJson(), ContentType.Json), cancellationToken);
    }

    /// <summary><c>PUT</c> with <paramref name="ifMatch"/> as the header's text, when there is one.</summary>
    public Task<RestResponse> UpdateRawAsync(Guid projectId, Guid channelId, CaseBody body, string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest($"{Channels(projectId)}/{channelId:D}", Method.Put).AddStringBody(body.ToJson(), ContentType.Json);
        return SendAsync(ifMatch is null ? request : request.AddHeader("If-Match", ifMatch), cancellationToken);
    }

    public Task<RestResponse> DeleteRawAsync(Guid projectId, Guid channelId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Channels(projectId)}/{channelId:D}", Method.Delete), cancellationToken);

    public Task<RestResponse> DeliveriesRawAsync(Guid projectId, Guid channelId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Channels(projectId)}/{channelId:D}/deliveries"), cancellationToken);

    private static string Channels(Guid projectId) => $"/api/v1/projects/{projectId:D}/notification-channels";

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
}
