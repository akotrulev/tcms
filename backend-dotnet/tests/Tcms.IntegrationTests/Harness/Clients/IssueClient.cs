using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/issues</c> and the project workflow it reads, as the bearer of <paramref name="token"/> — the write side the
/// project member list must agree with (plan 030 ports it).
/// </summary>
public sealed class IssueClient(ApiClient api, string token)
{
    /// <summary>The id of <paramref name="projectId"/>'s issue type called <paramref name="typeName"/>.</summary>
    public async Task<Guid> TypeIdAsync(Guid projectId, string typeName, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/workflow").AddHeader("Authorization", $"Bearer {token}");
        var response = await api.ExecuteAsync(request, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/workflow: {response.Content}");
        var workflow = ApiClient.Deserialize<ProjectWorkflow>(response);
        return workflow.Types.Single(type => type.Name == typeName).Id;
    }

    public Task<RestResponse> CreateRawAsync(IssueProbeDto issue, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            new RestRequest("/api/v1/issues", Method.Post).AddHeader("Authorization", $"Bearer {token}").AddJsonBody(issue),
            cancellationToken);

    public Task<RestResponse> CreateRawAsync(IssueDraftDto issue, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            new RestRequest("/api/v1/issues", Method.Post).AddHeader("Authorization", $"Bearer {token}").AddJsonBody(issue),
            cancellationToken);

    /// <summary>Files <paramref name="issue"/> and returns its display key, expecting <c>201</c>.</summary>
    public async Task<string> CreateAsync(IssueDraftDto issue, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(issue);
        var response = await CreateRawAsync(issue, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST /api/v1/issues '{issue.Title}': {response.Content}");
        return ApiClient.Deserialize<Issue>(response).Key;
    }

    public Task<RestResponse> DeleteRawAsync(string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            new RestRequest($"/api/v1/issues/{key}", Method.Delete).AddHeader("Authorization", $"Bearer {token}"), cancellationToken);

    /// <summary>The status of creating one issue assigned to each of <paramref name="assigneeIds"/>, by assignee.</summary>
    public async Task<IReadOnlyDictionary<Guid, HttpStatusCode>> CreateAssignedToEachAsync(
        Guid projectId, Guid typeId, IEnumerable<Guid> assigneeIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(assigneeIds);
        var statuses = new Dictionary<Guid, HttpStatusCode>();
        foreach (var assigneeId in assigneeIds)
        {
            var response = await CreateRawAsync(
                new IssueProbeDto { ProjectId = projectId, TypeId = typeId, Title = "Assignment probe", AssigneeId = assigneeId },
                cancellationToken);
            statuses[assigneeId] = response.StatusCode;
        }

        return statuses;
    }
}
