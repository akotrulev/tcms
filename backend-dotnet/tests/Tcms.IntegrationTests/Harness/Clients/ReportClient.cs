using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/reports</c>: the saved definitions (plan 031 B5 ports them), the generate, job, model,
/// capabilities and download operations (B7). Downloads ask for <c>*/*</c>, as the Java tests sent no <c>Accept</c> at all.
/// </summary>
public sealed class ReportClient(ApiClient api, string token)
{
    public Task<RestResponse> GenerateRawAsync(Guid projectId, CaseBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest($"{Reports(projectId)}/generate", Method.Post).AddStringBody(body.ToJson(), ContentType.Json);
        if (idempotencyKey is not null)
        {
            request.AddHeader("Idempotency-Key", idempotencyKey);
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    public async Task<ReportJob> GenerateAsync(Guid projectId, CaseBody body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await GenerateRawAsync(projectId, body, null, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST {Reports(projectId)}/generate: {response.Content}");
        return ApiClient.Deserialize<ReportJob>(response);
    }

    public Task<RestResponse> CapabilitiesRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        GetAsync($"{Reports(projectId)}/capabilities", cancellationToken);

    public async Task<ReportCapabilities> CapabilitiesAsync(Guid projectId, CancellationToken cancellationToken) =>
        await ReadAsync<ReportCapabilities>($"{Reports(projectId)}/capabilities", cancellationToken);

    public Task<RestResponse> JobsRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        GetAsync($"{Reports(projectId)}/jobs", cancellationToken);

    public async Task<IReadOnlyList<ReportJob>> JobsAsync(Guid projectId, CancellationToken cancellationToken) =>
        await ReadAsync<List<ReportJob>>($"{Reports(projectId)}/jobs", cancellationToken);

    public Task<RestResponse> JobRawAsync(Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        GetAsync($"{Reports(projectId)}/jobs/{jobId:D}", cancellationToken);

    public async Task<ReportJob> JobAsync(Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        await ReadAsync<ReportJob>($"{Reports(projectId)}/jobs/{jobId:D}", cancellationToken);

    public Task<RestResponse> ModelRawAsync(Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        DownloadRawAsync($"{Reports(projectId)}/jobs/{jobId:D}/model", cancellationToken);

    public Task<RestResponse> ContentRawAsync(Guid projectId, Guid artifactId, CancellationToken cancellationToken) =>
        DownloadRawAsync($"{Reports(projectId)}/artifacts/{artifactId:D}/content", cancellationToken);

    /// <summary>A path the server composed (<c>Location</c>, <c>downloadUrl</c>), followed as sent.</summary>
    public Task<RestResponse> FollowRawAsync(string path, CancellationToken cancellationToken) => DownloadRawAsync(path, cancellationToken);

    public Task<RestResponse> DefinitionsRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        GetAsync(Reports(projectId), cancellationToken);

    public async Task<IReadOnlyList<ReportDefinition>> DefinitionsAsync(Guid projectId, CancellationToken cancellationToken) =>
        await ReadAsync<List<ReportDefinition>>(Reports(projectId), cancellationToken);

    public Task<RestResponse> SaveRawAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest(Reports(projectId), Method.Post).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public async Task<ReportDefinition> SaveAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await SaveRawAsync(projectId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST {Reports(projectId)}: {response.Content}");
        return ApiClient.Deserialize<ReportDefinition>(response);
    }

    public Task<RestResponse> DeleteDefinitionRawAsync(Guid projectId, Guid definitionId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"{Reports(projectId)}/{definitionId:D}", Method.Delete)), cancellationToken);

    private static string Reports(Guid projectId) => $"/api/v1/projects/{projectId:D}/reports";

    private Task<RestResponse> GetAsync(string path, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(path)), cancellationToken);

    private Task<RestResponse> DownloadRawAsync(string path, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(path).AddHeader("Accept", "*/*")), cancellationToken);

    private async Task<T> ReadAsync<T>(string path, CancellationToken cancellationToken)
    {
        var response = await GetAsync(path, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {path}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
