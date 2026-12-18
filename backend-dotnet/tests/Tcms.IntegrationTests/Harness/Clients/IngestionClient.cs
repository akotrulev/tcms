using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/ingestions</c>: post a report, the history, one job and the verbatim upload (plan 028 B8 ports
/// them). <paramref name="token"/> is a session or an API token's secret; both go as <c>Bearer</c>.
/// </summary>
public sealed class IngestionClient(ApiClient api, string token)
{
    /// <summary><c>POST …/ingestions</c> with <paramref name="body"/> as written, and the key header when there is one.</summary>
    public Task<RestResponse> IngestRawAsync(Guid projectId, CaseBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest(Ingestions(projectId), Method.Post).AddStringBody(body.ToJson(), ContentType.Json);
        return api.ExecuteAsync(
            Authorized(idempotencyKey is null ? request : request.AddHeader("Idempotency-Key", idempotencyKey)), cancellationToken);
    }

    public async Task<IngestionJob> IngestAsync(
        Guid projectId, CaseBody body, string? idempotencyKey, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await IngestRawAsync(projectId, body, idempotencyKey, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST {Ingestions(projectId)} key '{idempotencyKey}': {response.Content}");
        return ApiClient.Deserialize<IngestionJob>(response);
    }

    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Ingestions(projectId))), cancellationToken);

    public async Task<IReadOnlyList<IngestionJobSummary>> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Ingestions(projectId)}: {response.Content}");
        return ApiClient.Deserialize<List<IngestionJobSummary>>(response);
    }

    public Task<RestResponse> GetRawAsync(Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"{Ingestions(projectId)}/{jobId:D}")), cancellationToken);

    /// <summary>The job at <paramref name="path"/> as served: a test that follows a <c>Location</c> builds no URL of its own.</summary>
    public async Task<IngestionJob> FollowAsync(string path, CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(Authorized(new RestRequest(path)), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {path}: {response.Content}");
        return ApiClient.Deserialize<IngestionJob>(response);
    }

    public Task<IngestionJob> GetAsync(Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        FollowAsync($"{Ingestions(projectId)}/{jobId:D}", cancellationToken);

    /// <summary><c>GET …/{jobId}/report</c>, taking any media type: two of the four dialects are XML.</summary>
    public Task<RestResponse> ReportRawAsync(Guid projectId, Guid jobId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"{Ingestions(projectId)}/{jobId:D}/report").AddOrUpdateHeader("Accept", "*/*")),
            cancellationToken);

    private static string Ingestions(Guid projectId) => $"/api/v1/projects/{projectId:D}/ingestions";

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
