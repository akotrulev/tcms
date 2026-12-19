using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/projects/{projectId}/cases/{caseId}/issue-links</c>: the tracker issues a case is annotated with (plan 029 Q2).</summary>
public sealed class IssueLinkClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Links(projectId, caseId)), cancellationToken);

    public async Task<IReadOnlyList<IssueLink>> ListAsync(Guid projectId, Guid caseId, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, caseId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Links(projectId, caseId)}: {response.Content}");
        return ApiClient.Deserialize<List<IssueLink>>(response);
    }

    public Task<RestResponse> LinkRawAsync(Guid projectId, Guid caseId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return SendAsync(new RestRequest(Links(projectId, caseId), Method.Post).AddStringBody(body.ToJson(), ContentType.Json), cancellationToken);
    }

    /// <summary>Links the issue; the create must answer <c>201</c>.</summary>
    public async Task<IssueLink> LinkAsync(Guid projectId, Guid caseId, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await LinkRawAsync(projectId, caseId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST {Links(projectId, caseId)}: {response.Content}");
        return ApiClient.Deserialize<IssueLink>(response);
    }

    public Task<RestResponse> UnlinkRawAsync(Guid projectId, Guid caseId, Guid linkId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Links(projectId, caseId)}/{linkId:D}", Method.Delete), cancellationToken);

    private static string Links(Guid projectId, Guid caseId) => $"/api/v1/projects/{projectId:D}/cases/{caseId:D}/issue-links";

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
}
