using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/repositories</c>: the code repositories a project spans and their build commands,
/// as the bearer of <paramref name="token"/> (plan 026 Q5).
/// </summary>
public sealed class ProjectRepositoryClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/repositories")), cancellationToken);

    /// <summary>The repositories, in the order served.</summary>
    public async Task<IReadOnlyList<ProjectRepository>> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, cancellationToken);
        Assert.That(
            response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/repositories: {response.Content}");
        return ApiClient.Deserialize<List<ProjectRepository>>(response);
    }

    public Task<RestResponse> AddRawAsync(Guid projectId, ProjectRepositoryInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/repositories", Method.Post).AddJsonBody(input)),
            cancellationToken);

    public async Task<ProjectRepository> AddAsync(
        Guid projectId, ProjectRepositoryInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await AddRawAsync(projectId, input, cancellationToken);
        Assert.That(
            response.StatusCode,
            Is.EqualTo(expected),
            $"POST /api/v1/projects/{projectId}/repositories '{input.Name}': {response.Content}");
        return ApiClient.Deserialize<ProjectRepository>(response);
    }

    public Task<RestResponse> EditRawAsync(
        Guid projectId, Guid repositoryId, ProjectRepositoryInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/repositories/{repositoryId:D}", Method.Patch).AddJsonBody(input)),
            cancellationToken);

    public async Task<ProjectRepository> EditAsync(
        Guid projectId, Guid repositoryId, ProjectRepositoryInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await EditRawAsync(projectId, repositoryId, input, cancellationToken);
        Assert.That(
            response.StatusCode,
            Is.EqualTo(expected),
            $"PATCH /api/v1/projects/{projectId}/repositories/{repositoryId}: {response.Content}");
        return ApiClient.Deserialize<ProjectRepository>(response);
    }

    /// <summary>
    /// <c>PATCH …/repositories/{id}</c> with <paramref name="body"/> as written: <c>stackId</c> absent leaves the stack, <c>null</c> clears
    /// it (plan 036), which <see cref="ProjectRepositoryInput"/> cannot say because it always sends the member.
    /// </summary>
    public Task<RestResponse> EditJsonRawAsync(Guid projectId, Guid repositoryId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/repositories/{repositoryId:D}", Method.Patch)
                .AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public Task<RestResponse> AddJsonRawAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/repositories", Method.Post)
                .AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public Task<RestResponse> DeleteRawAsync(Guid projectId, Guid repositoryId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/repositories/{repositoryId:D}", Method.Delete)),
            cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
