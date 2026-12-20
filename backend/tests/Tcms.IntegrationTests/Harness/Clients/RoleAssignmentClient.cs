using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/role-assignments</c>: granting, revoking and listing grants, as the bearer of <paramref name="token"/>.</summary>
public sealed class RoleAssignmentClient(ApiClient api, string token)
{
    public Task<RestResponse> GrantRawAsync(RoleAssignmentInput grant, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest("/api/v1/role-assignments", Method.Post).AddJsonBody(grant)), cancellationToken);

    public async Task<RoleAssignment> GrantAsync(RoleAssignmentInput grant, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await GrantRawAsync(grant, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/role-assignments {grant}: {response.Content}");
        return ApiClient.Deserialize<RoleAssignment>(response);
    }

    public Task<RestResponse> ChangeRawAsync(Guid assignmentId, RoleAssignmentChange change, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/role-assignments/{assignmentId:D}", Method.Patch).AddJsonBody(change)),
            cancellationToken);

    public async Task<RoleAssignment> ChangeAsync(
        Guid assignmentId, RoleAssignmentChange change, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ChangeRawAsync(assignmentId, change, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PATCH /api/v1/role-assignments/{assignmentId} {change}: {response.Content}");
        return ApiClient.Deserialize<RoleAssignment>(response);
    }

    public Task<RestResponse> RevokeRawAsync(Guid assignmentId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/role-assignments/{assignmentId:D}", Method.Delete).AddHeader("Accept", "application/json")),
            cancellationToken);

    public Task<RestResponse> ListRawAsync(Guid? projectId, CancellationToken cancellationToken)
    {
        var request = Authorized(new RestRequest("/api/v1/role-assignments"));
        if (projectId is { } project)
        {
            request.AddQueryParameter("projectId", project.ToString("D"));
        }

        return api.ExecuteAsync(request, cancellationToken);
    }

    /// <summary>The grants the caller may read, or only those on <paramref name="projectId"/>.</summary>
    public async Task<IReadOnlyList<RoleAssignment>> ListAsync(Guid? projectId, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/role-assignments?projectId={projectId}: {response.Content}");
        return ApiClient.Deserialize<List<RoleAssignment>>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
