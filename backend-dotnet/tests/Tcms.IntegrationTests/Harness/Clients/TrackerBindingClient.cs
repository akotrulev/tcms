using RestSharp;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/projects/{projectId}/tracker/bindings</c> and <c>…/tracker/connected-members</c>, raw (plan 029 Q3).</summary>
public sealed class TrackerBindingClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Bindings(projectId)), cancellationToken);

    public Task<RestResponse> GetRawAsync(Guid projectId, Guid bindingId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Bindings(projectId)}/{bindingId:D}"), cancellationToken);

    public Task<RestResponse> CreateRawAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return SendAsync(new RestRequest(Bindings(projectId), Method.Post).AddStringBody(body.ToJson(), ContentType.Json), cancellationToken);
    }

    /// <summary><c>PATCH</c> with <paramref name="ifMatch"/> as the header's text, when there is one.</summary>
    public Task<RestResponse> PatchRawAsync(Guid projectId, Guid bindingId, CaseBody body, string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest($"{Bindings(projectId)}/{bindingId:D}", Method.Patch).AddStringBody(body.ToJson(), ContentType.Json);
        return SendAsync(ifMatch is null ? request : request.AddHeader("If-Match", ifMatch), cancellationToken);
    }

    public Task<RestResponse> DeleteRawAsync(Guid projectId, Guid bindingId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Bindings(projectId)}/{bindingId:D}", Method.Delete), cancellationToken);

    public Task<RestResponse> ConnectedMembersRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/projects/{projectId:D}/tracker/connected-members"), cancellationToken);

    private static string Bindings(Guid projectId) => $"/api/v1/projects/{projectId:D}/tracker/bindings";

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
}
