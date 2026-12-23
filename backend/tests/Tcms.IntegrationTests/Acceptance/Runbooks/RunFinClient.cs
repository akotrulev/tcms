using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The run operations, and the one runbook operation these tests arrange with, as the bearer of <paramref name="token"/>. A raw call
/// answers whatever the server said; a typed one expects the contract's success status.
/// </summary>
public sealed class RunFinClient(ApiClient api, string token)
{
    public Task<RestResponse> StartRawAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest(Runs(releaseId), Method.Post), body), cancellationToken);

    public async Task<RunbookRun> StartAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<RunbookRun>(
            await StartRawAsync(releaseId, body, cancellationToken), HttpStatusCode.Created, $"POST {Runs(releaseId)} {body.ToJson()}");

    public Task<RestResponse> ResultRawAsync(
        Guid releaseId, Guid runId, Guid testId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest($"{Run(releaseId, runId)}/results/{testId:D}", Method.Put), body), cancellationToken);

    public async Task<RunResult> ResultAsync(
        Guid releaseId, Guid runId, Guid testId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<RunResult>(
            await ResultRawAsync(releaseId, runId, testId, body, cancellationToken),
            HttpStatusCode.OK,
            $"PUT {Run(releaseId, runId)}/results/{testId} {body.ToJson()}");

    public Task<RestResponse> FinishRawAsync(Guid releaseId, Guid runId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest($"{Run(releaseId, runId)}/finish", Method.Post), body), cancellationToken);

    public async Task<RunbookRun> FinishAsync(Guid releaseId, Guid runId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<RunbookRun>(
            await FinishRawAsync(releaseId, runId, body, cancellationToken),
            HttpStatusCode.OK,
            $"POST {Run(releaseId, runId)}/finish {body.ToJson()}");

    public async Task<RunbookRun> GetAsync(Guid releaseId, Guid runId, CancellationToken cancellationToken) =>
        Expect<RunbookRun>(
            await SendAsync(new RestRequest(Run(releaseId, runId)), cancellationToken),
            HttpStatusCode.OK,
            $"GET {Run(releaseId, runId)}");

    public async Task<IReadOnlyList<RunSummary>> ListAsync(Guid releaseId, Guid areaId, int part, CancellationToken cancellationToken)
    {
        var request = new RestRequest(Runs(releaseId)).AddQueryParameter("areaId", areaId.ToString("D")).AddQueryParameter("part", part);
        return Expect<List<RunSummary>>(
            await SendAsync(request, cancellationToken), HttpStatusCode.OK, $"GET {Runs(releaseId)}?areaId={areaId}&part={part}");
    }

    public Task<RestResponse> ConfirmRawAsync(
        Guid releaseId, Guid runId, Guid assumptionId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest($"{Run(releaseId, runId)}/assumptions/{assumptionId:D}", Method.Put), body), cancellationToken);

    public async Task<RunAssumption> ConfirmAsync(
        Guid releaseId, Guid runId, Guid assumptionId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<RunAssumption>(
            await ConfirmRawAsync(releaseId, runId, assumptionId, body, cancellationToken),
            HttpStatusCode.OK,
            $"PUT {Run(releaseId, runId)}/assumptions/{assumptionId} {body.ToJson()}");

    public async Task<RunbookTest> AddTestAsync(Guid projectId, Guid areaId, CaseBody body, CancellationToken cancellationToken)
    {
        var path = $"/api/v1/projects/{projectId:D}/runbook/tests";
        var request = With(new RestRequest(path, Method.Post), body).AddQueryParameter("areaId", areaId.ToString("D"));
        return Expect<RunbookTest>(
            await SendAsync(request, cancellationToken), HttpStatusCode.Created, $"POST {path}?areaId={areaId} {body.ToJson()}");
    }

    private static string Runs(Guid releaseId) => $"/api/v1/releases/{releaseId:D}/runbook-runs";

    private static string Run(Guid releaseId, Guid runId) => $"{Runs(releaseId)}/{runId:D}";

    private static RestRequest With(RestRequest request, CaseBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return request.AddStringBody(body.ToJson(), ContentType.Json);
    }

    private static T Expect<T>(RestResponse response, HttpStatusCode expected, string sent)
    {
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"{sent}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(request.AddHeader("Authorization", $"Bearer {token}"), cancellationToken);
}
