using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/runs</c>: list, read, create, clone and the status move, and the project's configurations
/// (plan 028 B4 ports them); one execution's read, its recorded result, its assignee and the bulk assignment (B5); its
/// evidence and defect links (B6) — the operations the run and execution tests drive (plan 028 Q2, Q3). Every body goes as
/// the test wrote it (<see cref="CaseBody"/>), because the endpoints read a member left out and a member sent as
/// <c>null</c> differently.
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

    /// <summary><c>GET …/runs</c> narrowed by the query parameters, each sent even when its value is empty.</summary>
    public Task<RestResponse> ListFilteredRawAsync(
        Guid projectId, CancellationToken cancellationToken, params (string Name, string Value)[] parameters)
    {
        var query = string.Join('&', parameters.Select(parameter => $"{parameter.Name}={Uri.EscapeDataString(parameter.Value)}"));
        return api.ExecuteAsync(Authorized(new RestRequest($"{Runs(projectId)}?{query}")), cancellationToken);
    }

    public Task<RestResponse> ConfigurationsRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/configurations")), cancellationToken);

    public Task<RestResponse> ExecutionRawAsync(Guid projectId, Guid runId, Guid executionId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Execution(projectId, runId, executionId))), cancellationToken);

    /// <summary><c>PATCH …/executions/{executionId}</c>, with the <c>If-Match</c> header when there is one.</summary>
    public Task<RestResponse> RecordRawAsync(
        Guid projectId, Guid runId, Guid executionId, CaseBody body, string? ifMatch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var request = new RestRequest(Execution(projectId, runId, executionId), Method.Patch).AddStringBody(body.ToJson(), ContentType.Json);
        return api.ExecuteAsync(Authorized(ifMatch is null ? request : request.AddHeader("If-Match", ifMatch)), cancellationToken);
    }

    public async Task<TestExecution> RecordAsync(
        Guid projectId,
        Guid runId,
        Guid executionId,
        CaseBody body,
        string? ifMatch,
        HttpStatusCode expected,
        CancellationToken cancellationToken)
    {
        var response = await RecordRawAsync(projectId, runId, executionId, body, ifMatch, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PATCH {Execution(projectId, runId, executionId)}: {response.Content}");
        return ApiClient.Deserialize<TestExecution>(response);
    }

    public Task<RestResponse> AssignRawAsync(
        Guid projectId, Guid runId, Guid executionId, CaseBody body, CancellationToken cancellationToken) =>
        PutAsync($"{Execution(projectId, runId, executionId)}/assignee", body, cancellationToken);

    /// <summary><c>POST …/executions/{executionId}/evidence</c> as multipart: the file, and the caption and step id when given.</summary>
    public Task<RestResponse> AttachEvidenceRawAsync(
        Guid projectId, Guid runId, Guid executionId, EvidenceUpload upload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(upload);
        var request = new RestRequest($"{Execution(projectId, runId, executionId)}/evidence", Method.Post)
            .AddFile("file", upload.Content, upload.Filename, upload.ContentType);
        if (upload.Caption is not null)
        {
            request.AddParameter("caption", upload.Caption);
        }

        if (upload.StepId is { } stepId)
        {
            request.AddParameter("stepId", stepId.ToString("D"));
        }

        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    /// <summary>The evidence upload with its file read from <paramref name="content"/> as it is sent (plan 035 Q1).</summary>
    public Task<RestResponse> AttachEvidenceStreamRawAsync(
        Guid projectId,
        Guid runId,
        Guid executionId,
        string filename,
        Stream content,
        Guid? stepId,
        CancellationToken cancellationToken)
    {
        var form = StreamedContent.FileForm(filename, "video/mp4", content);
        if (stepId is { } step)
        {
            form.Add(new StringContent(step.ToString("D")), "stepId");
        }

        return api.ExecuteAsync(
            Authorized(new RestRequest($"{Execution(projectId, runId, executionId)}/evidence", Method.Post).Carrying(form)),
            cancellationToken);
    }

    /// <summary>Uploads, which must answer <c>201</c>.</summary>
    public async Task<Evidence> AttachEvidenceAsync(
        Guid projectId, Guid runId, Guid executionId, EvidenceUpload upload, CancellationToken cancellationToken)
    {
        var response = await AttachEvidenceRawAsync(projectId, runId, executionId, upload, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST …/evidence {upload.Filename}: {response.Content}");
        return ApiClient.Deserialize<Evidence>(response);
    }

    /// <summary>A download through <paramref name="url"/>, the path the server advertised for the file.</summary>
    public Task<RestResponse> EvidenceContentRawAsync(string url, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(url)), cancellationToken);

    public Task<RestResponse> DeleteEvidenceRawAsync(
        Guid projectId, Guid runId, Guid executionId, Guid evidenceId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"{Execution(projectId, runId, executionId)}/evidence/{evidenceId:D}", Method.Delete)),
            cancellationToken);

    public Task<RestResponse> LinkDefectRawAsync(
        Guid projectId, Guid runId, Guid executionId, CaseBody body, CancellationToken cancellationToken) =>
        PostAsync($"{Execution(projectId, runId, executionId)}/defects", body, null, cancellationToken);

    public async Task<DefectLink> LinkDefectAsync(
        Guid projectId, Guid runId, Guid executionId, CaseBody body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await LinkDefectRawAsync(projectId, runId, executionId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST …/executions/{executionId}/defects: {response.Content}");
        return ApiClient.Deserialize<DefectLink>(response);
    }

    public Task<RestResponse> UnlinkDefectRawAsync(
        Guid projectId, Guid runId, Guid executionId, Guid linkId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"{Execution(projectId, runId, executionId)}/defects/{linkId:D}", Method.Delete)),
            cancellationToken);

    private static string Runs(Guid projectId) => $"/api/v1/projects/{projectId:D}/runs";

    private static string Execution(Guid projectId, Guid runId, Guid executionId) =>
        $"{Runs(projectId)}/{runId:D}/executions/{executionId:D}";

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
