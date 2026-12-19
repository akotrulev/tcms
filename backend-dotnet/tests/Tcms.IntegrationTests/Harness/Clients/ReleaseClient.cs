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

    public Task<RestResponse> CreateRawAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/releases", Method.Post).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public async Task<Release> CreateAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await CreateRawAsync(projectId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST /api/v1/projects/{projectId}/releases: {response.Content}");
        return ApiClient.Deserialize<Release>(response);
    }

    /// <summary>Creates a release carrying only <paramref name="version"/>, which must be accepted; answers its id.</summary>
    public async Task<Guid> CreateVersionAsync(Guid projectId, string version, CancellationToken cancellationToken) =>
        (await CreateAsync(projectId, new CaseBody().With("version", version), cancellationToken)).Id;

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

    public Task<RestResponse> DeleteRawAsync(Guid releaseId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/releases/{releaseId:D}", Method.Delete)), cancellationToken);

    public Task<RestResponse> PublishRawAsync(Guid releaseId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/releases/{releaseId:D}/publish", Method.Post)), cancellationToken);

    public async Task<Release> PublishAsync(Guid releaseId, CancellationToken cancellationToken)
    {
        var response = await PublishRawAsync(releaseId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST /api/v1/releases/{releaseId}/publish: {response.Content}");
        return ApiClient.Deserialize<Release>(response);
    }

    public Task<RestResponse> ReadinessRawAsync(Guid releaseId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/releases/{releaseId:D}/readiness")), cancellationToken);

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
