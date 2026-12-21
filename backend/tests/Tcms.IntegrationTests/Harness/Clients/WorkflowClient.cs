using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/projects/{projectId}/workflow</c>: the document, its replacement and a status's removal (plan 030 Q1).</summary>
public sealed class WorkflowClient(ApiClient api, string token)
{
    public Task<RestResponse> GetRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Path(projectId))), cancellationToken);

    public async Task<ProjectWorkflow> GetAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Path(projectId)}: {response.Content}");
        return ApiClient.Deserialize<ProjectWorkflow>(response);
    }

    public Task<RestResponse> PutRawAsync(Guid projectId, ProjectWorkflow document, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest(Path(projectId), Method.Put)
                .AddStringBody(JsonSerializer.Serialize(document, TcmsJson.Options), ContentType.Json)),
            cancellationToken);

    /// <summary>
    /// <c>PUT …/workflow</c> with a body written member by member: what a settings screen sends for a status it has just added, which has no
    /// <c>id</c> (plan 037 Q1).
    /// </summary>
    public Task<RestResponse> PutJsonRawAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest(Path(projectId), Method.Put).AddStringBody(body.ToJson(), ContentType.Json)), cancellationToken);
    }

    public async Task<ProjectWorkflow> PutAsync(Guid projectId, ProjectWorkflow document, CancellationToken cancellationToken)
    {
        var response = await PutRawAsync(projectId, document, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT {Path(projectId)}: {response.Content}");
        return ApiClient.Deserialize<ProjectWorkflow>(response);
    }

    /// <summary><c>DELETE …/workflow/statuses/{statusId}</c>, moving the status's work to <paramref name="reassignToStatusId"/>.</summary>
    public Task<RestResponse> RemoveStatusRawAsync(
        Guid projectId, Guid statusId, Guid reassignToStatusId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"{Path(projectId)}/statuses/{statusId:D}", Method.Delete)
                .AddStringBody(new CaseBody().With("reassignToStatusId", reassignToStatusId).ToJson(), ContentType.Json)),
            cancellationToken);

    private static string Path(Guid projectId) => $"/api/v1/projects/{projectId:D}/workflow";

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
