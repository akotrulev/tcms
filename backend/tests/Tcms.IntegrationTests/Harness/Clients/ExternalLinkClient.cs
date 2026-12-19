using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/projects/{projectId}/cases/{caseId}/external-links</c>: a case pointing at code or at a document elsewhere (plan 029 Q2).</summary>
public sealed class ExternalLinkClient(ApiClient api, string token)
{
    public Task<RestResponse> LinkRawAsync(Guid projectId, Guid caseId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return SendAsync(new RestRequest(Links(projectId, caseId), Method.Post).AddStringBody(body.ToJson(), ContentType.Json), cancellationToken);
    }

    /// <summary>Links the case; a link that did not exist must answer <c>201</c>.</summary>
    public async Task<ExternalLink> LinkAsync(Guid projectId, Guid caseId, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await LinkRawAsync(projectId, caseId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST {Links(projectId, caseId)}: {response.Content}");
        return ApiClient.Deserialize<ExternalLink>(response);
    }

    public Task<RestResponse> RelabelRawAsync(Guid projectId, Guid caseId, Guid linkId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return SendAsync(
            new RestRequest($"{Links(projectId, caseId)}/{linkId:D}", Method.Patch).AddStringBody(body.ToJson(), ContentType.Json), cancellationToken);
    }

    public Task<RestResponse> UnlinkRawAsync(Guid projectId, Guid caseId, Guid linkId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Links(projectId, caseId)}/{linkId:D}", Method.Delete), cancellationToken);

    private static string Links(Guid projectId, Guid caseId) => $"/api/v1/projects/{projectId:D}/cases/{caseId:D}/external-links";

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
}
