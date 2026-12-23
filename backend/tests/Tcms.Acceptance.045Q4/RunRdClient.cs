using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The run operations and the two runbook writes these tests arrange with, as the bearer of <paramref name="token"/>. Every call expects the
/// contract's success status.
/// </summary>
public sealed class RunRdClient(ApiClient api, string token)
{
    public Task<RunbookRun> StartAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync<RunbookRun>(
            With(new RestRequest(Runs(releaseId), Method.Post), body), HttpStatusCode.Created, body, cancellationToken);

    public Task<RunResult> ResultAsync(Guid releaseId, Guid runId, Guid testId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync<RunResult>(
            With(new RestRequest($"{Run(releaseId, runId)}/results/{testId:D}", Method.Put), body),
            HttpStatusCode.OK,
            body,
            cancellationToken);

    public Task<RunbookRun> FinishAsync(Guid releaseId, Guid runId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync<RunbookRun>(
            With(new RestRequest($"{Run(releaseId, runId)}/finish", Method.Post), body), HttpStatusCode.OK, body, cancellationToken);

    public Task<RunbookRun> GetAsync(Guid releaseId, Guid runId, CancellationToken cancellationToken) =>
        SendAsync<RunbookRun>(new RestRequest(Run(releaseId, runId)), HttpStatusCode.OK, null, cancellationToken);

    public Task<RunbookNotes> SetNotesAsync(Guid projectId, Guid areaId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync<RunbookNotes>(
            With(new RestRequest($"{Runbook(projectId)}/notes", Method.Put), body).AddQueryParameter("areaId", areaId.ToString("D")),
            HttpStatusCode.OK,
            body,
            cancellationToken);

    public Task<RunbookTest> AddTestAsync(Guid projectId, Guid areaId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync<RunbookTest>(
            With(new RestRequest($"{Runbook(projectId)}/tests", Method.Post), body).AddQueryParameter("areaId", areaId.ToString("D")),
            HttpStatusCode.Created,
            body,
            cancellationToken);

    private static string Runbook(Guid projectId) => $"/api/v1/projects/{projectId:D}/runbook";

    private static string Runs(Guid releaseId) => $"/api/v1/releases/{releaseId:D}/runbook-runs";

    private static string Run(Guid releaseId, Guid runId) => $"{Runs(releaseId)}/{runId:D}";

    private static RestRequest With(RestRequest request, CaseBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return request.AddStringBody(body.ToJson(), ContentType.Json);
    }

    private async Task<T> SendAsync<T>(
        RestRequest request, HttpStatusCode expected, CaseBody? sent, CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(request.AddHeader("Authorization", $"Bearer {token}"), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"{request.Method} {request.Resource} {sent?.ToJson()}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }
}
