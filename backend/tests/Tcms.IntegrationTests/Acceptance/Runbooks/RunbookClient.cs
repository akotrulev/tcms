using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The six runbook operations as the bearer of <paramref name="token"/>. A raw call answers whatever the server said; a typed one expects
/// the contract's success status. A null area is "No area" and is left off the request; a null test is the notes' history.
/// </summary>
public sealed class RunbookClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/projects/{projectId:D}/runbooks"), cancellationToken);

    public async Task<IReadOnlyList<RunbookSummary>> ListAsync(Guid projectId, CancellationToken cancellationToken) =>
        Expect<List<RunbookSummary>>(
            await ListRawAsync(projectId, cancellationToken), HttpStatusCode.OK, $"GET /projects/{projectId}/runbooks");

    public Task<RestResponse> GetRawAsync(Guid projectId, Guid? areaId, CancellationToken cancellationToken) =>
        SendAsync(Area(new RestRequest(RunbookPath(projectId)), areaId), cancellationToken);

    public async Task<Runbook> GetAsync(Guid projectId, Guid? areaId, CancellationToken cancellationToken) =>
        Expect<Runbook>(
            await GetRawAsync(projectId, areaId, cancellationToken), HttpStatusCode.OK, $"GET {RunbookPath(projectId)}?areaId={areaId}");

    public Task<RestResponse> SetNotesRawAsync(Guid projectId, Guid? areaId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(Area(new RestRequest($"{RunbookPath(projectId)}/notes", Method.Put), areaId), body), cancellationToken);

    public async Task<RunbookNotes> SetNotesAsync(Guid projectId, Guid? areaId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<RunbookNotes>(
            await SetNotesRawAsync(projectId, areaId, body, cancellationToken),
            HttpStatusCode.OK,
            $"PUT {RunbookPath(projectId)}/notes?areaId={areaId} {body.ToJson()}");

    public Task<RestResponse> AddTestRawAsync(Guid projectId, Guid? areaId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(Area(new RestRequest($"{RunbookPath(projectId)}/tests", Method.Post), areaId), body), cancellationToken);

    public async Task<RunbookTest> AddTestAsync(Guid projectId, Guid? areaId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<RunbookTest>(
            await AddTestRawAsync(projectId, areaId, body, cancellationToken),
            HttpStatusCode.Created,
            $"POST {RunbookPath(projectId)}/tests?areaId={areaId} {body.ToJson()}");

    public Task<RestResponse> UpdateTestRawAsync(Guid testId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest($"/api/v1/runbook-tests/{testId:D}", Method.Put), body), cancellationToken);

    public async Task<RunbookTest> UpdateTestAsync(Guid testId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<RunbookTest>(
            await UpdateTestRawAsync(testId, body, cancellationToken),
            HttpStatusCode.OK,
            $"PUT /runbook-tests/{testId} {body.ToJson()}");

    public Task<RestResponse> RevisionsRawAsync(Guid projectId, Guid? areaId, Guid? testId, CancellationToken cancellationToken)
    {
        var request = Area(new RestRequest($"{RunbookPath(projectId)}/revisions"), areaId);
        if (testId is { } test)
        {
            request.AddQueryParameter("testId", test.ToString("D"));
        }

        return SendAsync(request, cancellationToken);
    }

    public async Task<IReadOnlyList<RunbookRevision>> RevisionsAsync(
        Guid projectId, Guid? areaId, Guid? testId, CancellationToken cancellationToken) =>
        Expect<List<RunbookRevision>>(
            await RevisionsRawAsync(projectId, areaId, testId, cancellationToken),
            HttpStatusCode.OK,
            $"GET {RunbookPath(projectId)}/revisions?areaId={areaId}&testId={testId}");

    private static string RunbookPath(Guid projectId) => $"/api/v1/projects/{projectId:D}/runbook";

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
