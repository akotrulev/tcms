using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/projects/{projectId}/automation-mappings</c>: the list, the confirmation and the delete (plan 028 B8 ports them).</summary>
public sealed class AutomationMappingClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Mappings(projectId))), cancellationToken);

    public async Task<IReadOnlyList<AutomationMapping>> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Mappings(projectId)}: {response.Content}");
        return ApiClient.Deserialize<List<AutomationMapping>>(response);
    }

    public Task<RestResponse> ConfirmRawAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest(Mappings(projectId), Method.Post).AddStringBody(body.ToJson(), ContentType.Json)), cancellationToken);
    }

    /// <summary>A confirmation that must answer <c>200</c>, whether it created the binding or re-pointed it.</summary>
    public async Task<AutomationMapping> ConfirmAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await ConfirmRawAsync(projectId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST {Mappings(projectId)} {body.ToJson()}: {response.Content}");
        return ApiClient.Deserialize<AutomationMapping>(response);
    }

    public Task<RestResponse> DeleteRawAsync(Guid projectId, Guid mappingId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"{Mappings(projectId)}/{mappingId:D}", Method.Delete)), cancellationToken);

    private static string Mappings(Guid projectId) => $"/api/v1/projects/{projectId:D}/automation-mappings";

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
