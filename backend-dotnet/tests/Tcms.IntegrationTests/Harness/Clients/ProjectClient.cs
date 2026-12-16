using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects</c>: the projects the bearer of <paramref name="token"/> can see, one of them, and its members.
/// </summary>
public sealed class ProjectClient(ApiClient api, string token)
{
    public Task<RestResponse> GetRawAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}");
        if (token.Length > 0)
        {
            request.AddHeader("Authorization", $"Bearer {token}");
        }

        return api.ExecuteAsync(request, cancellationToken);
    }

    /// <summary>Reads the project <paramref name="times"/> times and returns every answer, in order.</summary>
    public async Task<IReadOnlyList<RestResponse>> GetRawRepeatedlyAsync(Guid projectId, int times, CancellationToken cancellationToken)
    {
        var responses = new List<RestResponse>();
        foreach (var _ in Enumerable.Range(0, times))
        {
            responses.Add(await GetRawAsync(projectId, cancellationToken));
        }

        return responses;
    }

    /// <summary>The projects the caller can see; an empty list is a real answer.</summary>
    public async Task<IReadOnlyList<Tcms.Http.Contract.Project>> ListAsync(CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(Authorized(new RestRequest("/api/v1/projects")), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects: {response.Content}");
        return ApiClient.Deserialize<List<Tcms.Http.Contract.Project>>(response);
    }

    public Task<RestResponse> MembersRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/members")), cancellationToken);

    /// <summary>Who can be given work on <paramref name="projectId"/>, in the order the server sends them.</summary>
    public async Task<IReadOnlyList<UserRef>> MembersAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await MembersRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/members: {response.Content}");
        return ApiClient.Deserialize<List<UserRef>>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
