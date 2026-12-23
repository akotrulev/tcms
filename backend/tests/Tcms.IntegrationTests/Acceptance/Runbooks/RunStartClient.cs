using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The run operations, the project upload link and the few runbook operations a run needs, as the bearer of <paramref name="token"/>. A raw
/// call answers whatever the server said; a typed one expects the contract's success status. A null area is "No area" and is left off.
/// </summary>
public sealed class RunStartClient(ApiClient api, string token)
{
    public Task<RestResponse> StartRawAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest(Runs(releaseId), Method.Post), body), cancellationToken);

    public async Task<RunbookRun> StartAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<RunbookRun>(
            await StartRawAsync(releaseId, body, cancellationToken),
            HttpStatusCode.Created,
            $"POST {Runs(releaseId)} {body.ToJson()}");

    public Task<RestResponse> ListRawAsync(Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        SendAsync(Area(new RestRequest(Runs(releaseId)), areaId).AddQueryParameter("part", part), cancellationToken);

    public async Task<IReadOnlyList<RunSummary>> ListAsync(
        Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        Expect<List<RunSummary>>(
            await ListRawAsync(releaseId, areaId, part, cancellationToken),
            HttpStatusCode.OK,
            $"GET {Runs(releaseId)}?areaId={areaId}&part={part}");

    public Task<RestResponse> GetRawAsync(Guid releaseId, Guid runId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Run(releaseId, runId)), cancellationToken);

    public async Task<RunbookRun> GetAsync(Guid releaseId, Guid runId, CancellationToken cancellationToken) =>
        Expect<RunbookRun>(
            await GetRawAsync(releaseId, runId, cancellationToken), HttpStatusCode.OK, $"GET {Run(releaseId, runId)}");

    public Task<RestResponse> ResultRawAsync(
        Guid releaseId, Guid runId, Guid testId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest(Result(releaseId, runId, testId), Method.Put), body), cancellationToken);

    public async Task<RunResult> ResultAsync(
        Guid releaseId, Guid runId, Guid testId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<RunResult>(
            await ResultRawAsync(releaseId, runId, testId, body, cancellationToken),
            HttpStatusCode.OK,
            $"PUT {Result(releaseId, runId, testId)} {body.ToJson()}");

    /// <summary>A result file's bytes; a null <paramref name="range"/> sends no <c>Range</c> header.</summary>
    public Task<RestResponse> FileRawAsync(
        Guid releaseId, Guid runId, Guid attachmentId, string? range, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"{File(releaseId, runId, attachmentId)}/content").AddOrUpdateHeader("Accept", "*/*");
        return SendAsync(range is null ? request : request.AddHeader("Range", range), cancellationToken);
    }

    public Task<RestResponse> RemoveFileRawAsync(
        Guid releaseId, Guid runId, Guid attachmentId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(File(releaseId, runId, attachmentId), Method.Delete), cancellationToken);

    public Task<RestResponse> ProjectLinkRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/projects/{projectId:D}/upload-links", Method.Post), cancellationToken);

    public async Task<UploadLink> ProjectLinkAsync(Guid projectId, CancellationToken cancellationToken) =>
        Expect<UploadLink>(
            await ProjectLinkRawAsync(projectId, cancellationToken),
            HttpStatusCode.Created,
            $"POST /api/v1/projects/{projectId}/upload-links");

    public async Task<Runbook> RunbookAsync(Guid projectId, Guid areaId, CancellationToken cancellationToken) =>
        Expect<Runbook>(
            await SendAsync(Area(new RestRequest($"/api/v1/projects/{projectId:D}/runbook"), areaId), cancellationToken),
            HttpStatusCode.OK,
            $"GET /api/v1/projects/{projectId}/runbook?areaId={areaId}");

    public async Task<IReadOnlyList<RunbookSummary>> RunbooksAsync(Guid projectId, CancellationToken cancellationToken) =>
        Expect<List<RunbookSummary>>(
            await SendAsync(new RestRequest($"/api/v1/projects/{projectId:D}/runbooks"), cancellationToken),
            HttpStatusCode.OK,
            $"GET /api/v1/projects/{projectId}/runbooks");

    public async Task<RunbookTest> AddTestAsync(Guid projectId, Guid areaId, CaseBody body, CancellationToken cancellationToken)
    {
        var request = Area(new RestRequest($"/api/v1/projects/{projectId:D}/runbook/tests", Method.Post), areaId);
        return Expect<RunbookTest>(
            await SendAsync(With(request, body), cancellationToken),
            HttpStatusCode.Created,
            $"POST /api/v1/projects/{projectId}/runbook/tests?areaId={areaId} {body.ToJson()}");
    }

    public async Task<RunbookTest> UpdateTestAsync(Guid testId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<RunbookTest>(
            await SendAsync(With(new RestRequest($"/api/v1/runbook-tests/{testId:D}", Method.Put), body), cancellationToken),
            HttpStatusCode.OK,
            $"PUT /api/v1/runbook-tests/{testId} {body.ToJson()}");

    public static string FilePath(Guid releaseId, Guid runId, Guid attachmentId) => $"{File(releaseId, runId, attachmentId)}/content";

    private static string Runs(Guid releaseId) => $"/api/v1/releases/{releaseId:D}/runbook-runs";

    private static string Run(Guid releaseId, Guid runId) => $"{Runs(releaseId)}/{runId:D}";

    private static string Result(Guid releaseId, Guid runId, Guid testId) => $"{Run(releaseId, runId)}/results/{testId:D}";

    private static string File(Guid releaseId, Guid runId, Guid attachmentId) =>
        $"{Run(releaseId, runId)}/attachments/{attachmentId:D}";

    private static RestRequest Area(RestRequest request, Guid? areaId)
    {
        if (areaId is { } area)
        {
            request.AddQueryParameter("areaId", area.ToString("D"));
        }

        return request;
    }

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
