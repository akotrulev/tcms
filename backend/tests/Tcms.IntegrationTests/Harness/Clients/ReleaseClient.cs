using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// The releases of a project, one release and what hangs off it, and the roadmap (plan 030 Q2). Bodies are <see cref="CaseBody"/>
/// where an absent member and a sent one differ.
/// </summary>
public sealed class ReleaseClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/releases")), cancellationToken);

    public async Task<IReadOnlyList<ReleaseSummary>> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/releases: {response.Content}");
        return ApiClient.Deserialize<List<ReleaseSummary>>(response);
    }

    /// <summary>The list narrowed by <c>stackId</c> and <c>status</c> (plan 036), each filter sent as written.</summary>
    public Task<RestResponse> ListRawAsync(
        Guid projectId, CancellationToken cancellationToken, params (string Name, string Value)[] filters)
    {
        ArgumentNullException.ThrowIfNull(filters);
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/releases");
        foreach (var (name, value) in filters)
        {
            request.AddQueryParameter(name, value);
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<IReadOnlyList<ReleaseSummary>> ListAsync(
        Guid projectId, CancellationToken cancellationToken, params (string Name, string Value)[] filters)
    {
        var response = await ListRawAsync(projectId, cancellationToken, filters);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/releases: {response.Content}");
        return ApiClient.Deserialize<List<ReleaseSummary>>(response);
    }

    public Task<RestResponse> GetRawAsync(Guid releaseId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/releases/{releaseId:D}")), cancellationToken);

    public async Task<Release> GetAsync(Guid releaseId, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(releaseId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/releases/{releaseId}: {response.Content}");
        return ApiClient.Deserialize<Release>(response);
    }

    public Task<RestResponse> UpdateRawAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/releases/{releaseId:D}", Method.Patch).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public async Task<Release> UpdateAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await UpdateRawAsync(releaseId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PATCH /api/v1/releases/{releaseId}: {response.Content}");
        return ApiClient.Deserialize<Release>(response);
    }

    public Task<RestResponse> ReadinessRawAsync(Guid releaseId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/releases/{releaseId:D}/readiness")), cancellationToken);

    public async Task<ReleaseReadiness> ReadinessAsync(Guid releaseId, CancellationToken cancellationToken)
    {
        var response = await ReadinessRawAsync(releaseId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/releases/{releaseId}/readiness: {response.Content}");
        return ApiClient.Deserialize<ReleaseReadiness>(response);
    }

    public Task<RestResponse> RoadmapRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/roadmap")), cancellationToken);

    public async Task<Roadmap> RoadmapAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await RoadmapRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/roadmap: {response.Content}");
        return ApiClient.Deserialize<Roadmap>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
