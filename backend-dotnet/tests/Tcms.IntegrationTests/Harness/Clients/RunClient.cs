using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/runs</c>: list, read, create, clone and the status move (plan 028 B4 ports them), and one
/// execution's read, its assignee and the bulk assignment (B5) — the operations the run, clone and bulk-assignment tests drive
/// (plan 028 Q2). Every body goes as the test wrote it (<see cref="CaseBody"/>), because the endpoints read a member left out
/// and a member sent as <c>null</c> differently.
/// </summary>
public sealed class RunClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Runs(projectId))), cancellationToken);

    public Task<RestResponse> GetRawAsync(Guid projectId, Guid runId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"{Runs(projectId)}/{runId:D}")), cancellationToken);

    public async Task<TestRunDetail> GetAsync(Guid projectId, Guid runId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(projectId, runId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET {Runs(projectId)}/{runId}: {response.Content}");
        return ApiClient.Deserialize<TestRunDetail>(response);
    }

    /// <summary><c>POST …/runs</c>, with the <c>Idempotency-Key</c> header when there is one.</summary>
    public Task<RestResponse> CreateRawAsync(Guid projectId, CaseBody body, string? idempotencyKey, CancellationToken cancellationToken) =>
        PostAsync(Runs(projectId), body, idempotencyKey, cancellationToken);

    public async Task<TestRun> CreateAsync(
        Guid projectId, CaseBody body, string? idempotencyKey, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await CreateRawAsync(projectId, body, idempotencyKey, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST {Runs(projectId)}: {response.Content}");
        return ApiClient.Deserialize<TestRun>(response);
    }

    public Task<RestResponse> CloneRawAsync(
        Guid projectId, Guid runId, CaseBody body, string? idempotencyKey, CancellationToken cancellationToken) =>
        PostAsync($"{Runs(projectId)}/{runId:D}/clone", body, idempotencyKey, cancellationToken);

    public async Task<TestRun> CloneAsync(
        Guid projectId, Guid runId, CaseBody body, string? idempotencyKey, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await CloneRawAsync(projectId, runId, body, idempotencyKey, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST {Runs(projectId)}/{runId}/clone: {response.Content}");
        return ApiClient.Deserialize<TestRun>(response);
    }

    public Task<RestResponse> SetStatusRawAsync(Guid projectId, Guid runId, CaseBody body, CancellationToken cancellationToken) =>
        PutAsync($"{Runs(projectId)}/{runId:D}/status", body, cancellationToken);

    public async Task<TestRun> SetStatusAsync(
        Guid projectId, Guid runId, CaseBody body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await SetStatusRawAsync(projectId, runId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT {Runs(projectId)}/{runId}/status: {response.Content}");
        return ApiClient.Deserialize<TestRun>(response);
    }

    public async Task<TestExecution> ExecutionAsync(
        Guid projectId, Guid runId, Guid executionId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var path = $"{Runs(projectId)}/{runId:D}/executions/{executionId:D}";
        var response = await api.ExecuteAsync(Authorized(new RestRequest(path)), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET {path}: {response.Content}");
        return ApiClient.Deserialize<TestExecution>(response);
    }

    public async Task<TestExecution> AssignAsync(
        Guid projectId, Guid runId, Guid executionId, CaseBody body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var path = $"{Runs(projectId)}/{runId:D}/executions/{executionId:D}/assignee";
        var response = await PutAsync(path, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT {path}: {response.Content}");
        return ApiClient.Deserialize<TestExecution>(response);
    }

    public Task<RestResponse> BulkRawAsync(Guid projectId, Guid runId, CaseBody body, CancellationToken cancellationToken) =>
        PostAsync($"{Runs(projectId)}/{runId:D}/executions/bulk", body, null, cancellationToken);

    public async Task<ExecutionBulkResult> BulkAsync(
        Guid projectId, Guid runId, CaseBody body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await BulkRawAsync(projectId, runId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST {Runs(projectId)}/{runId}/executions/bulk: {response.Content}");
        return ApiClient.Deserialize<ExecutionBulkResult>(response);
    }

    private static string Runs(Guid projectId) => $"/api/v1/projects/{projectId:D}/runs";

    private Task<RestResponse> PostAsync(string path, CaseBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest(path, Method.Post).AddStringBody(body.ToJson(), ContentType.Json);
        return api.ExecuteAsync(
            Authorized(idempotencyKey is null ? request : request.AddHeader("Idempotency-Key", idempotencyKey)), cancellationToken);
    }

    private Task<RestResponse> PutAsync(string path, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest(path, Method.Put).AddStringBody(body.ToJson(), ContentType.Json)), cancellationToken);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
