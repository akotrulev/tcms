using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// The findings of one release as the bearer of <paramref name="token"/>: what recording them needs and what verifying, ruling and closing
/// them does. A raw call answers whatever the server said; a typed one expects the contract's success status.
/// </summary>
public sealed class LogFindingClient(ApiClient api, string token, Guid releaseId)
{
    public async Task<Finding> RecordAsync(Guid runId, CaseBody report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        var body = report.Copy().With("runId", runId);
        return Expect<Finding>(
            await SendAsync(With(new RestRequest(Findings, Method.Post), body), cancellationToken),
            HttpStatusCode.Created,
            $"POST {Findings} {body.ToJson()}");
    }

    public Task<RestResponse> GetRawAsync(Guid findingId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Finding(findingId)), cancellationToken);

    public async Task<Finding> GetAsync(Guid findingId, CancellationToken cancellationToken) =>
        Expect<Finding>(await GetRawAsync(findingId, cancellationToken), HttpStatusCode.OK, $"GET {Finding(findingId)}");

    public Task<RestResponse> UpdateRawAsync(Guid findingId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest(Finding(findingId), Method.Put), body), cancellationToken);

    public async Task<Finding> UpdateAsync(Guid findingId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<Finding>(
            await UpdateRawAsync(findingId, body, cancellationToken),
            HttpStatusCode.OK,
            $"PUT {Finding(findingId)} {body.ToJson()}");

    public async Task<FindingNote> NoteAsync(Guid findingId, string text, CancellationToken cancellationToken)
    {
        var path = $"{Finding(findingId)}/notes";
        return Expect<FindingNote>(
            await SendAsync(With(new RestRequest(path, Method.Post), new CaseBody().With("body", text)), cancellationToken),
            HttpStatusCode.Created,
            $"POST {path} {text}");
    }

    public Task<RestResponse> SimilarRawAsync(Guid findingId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Finding(findingId)}/similar"), cancellationToken);

    public async Task<SimilarToFinding> SimilarAsync(Guid findingId, CancellationToken cancellationToken) =>
        Expect<SimilarToFinding>(
            await SimilarRawAsync(findingId, cancellationToken), HttpStatusCode.OK, $"GET {Finding(findingId)}/similar");

    public Task<RestResponse> LogRawAsync(Guid findingId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest($"{Finding(findingId)}/log", Method.Post), body), cancellationToken);

    public async Task<Finding> LogAsync(Guid findingId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<Finding>(
            await LogRawAsync(findingId, body, cancellationToken),
            HttpStatusCode.OK,
            $"POST {Finding(findingId)}/log {body.ToJson()}");

    public Task<RestResponse> CloseRawAsync(Guid findingId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest($"{Finding(findingId)}/closure", Method.Put), body), cancellationToken);

    public async Task<Finding> CloseAsync(Guid findingId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<Finding>(
            await CloseRawAsync(findingId, body, cancellationToken),
            HttpStatusCode.OK,
            $"PUT {Finding(findingId)}/closure {body.ToJson()}");

    public Task<RestResponse> ReopenRawAsync(Guid findingId, int rowVersion, CancellationToken cancellationToken) =>
        SendAsync(
            new RestRequest($"{Finding(findingId)}/closure", Method.Delete).AddQueryParameter("rowVersion", rowVersion),
            cancellationToken);

    public async Task<Finding> ReopenAsync(Guid findingId, int rowVersion, CancellationToken cancellationToken) =>
        Expect<Finding>(
            await ReopenRawAsync(findingId, rowVersion, cancellationToken),
            HttpStatusCode.OK,
            $"DELETE {Finding(findingId)}/closure?rowVersion={rowVersion}");

    public Task<RestResponse> FileRawAsync(Guid findingId, Guid attachmentId, CancellationToken cancellationToken) =>
        SendAsync(
            new RestRequest($"{Finding(findingId)}/attachments/{attachmentId:D}/content").AddOrUpdateHeader("Accept", "*/*"),
            cancellationToken);

    public Task<RestResponse> RemoveFileRawAsync(Guid findingId, Guid attachmentId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Finding(findingId)}/attachments/{attachmentId:D}", Method.Delete), cancellationToken);

    private string Findings => $"/api/v1/releases/{releaseId:D}/findings";

    private string Finding(Guid findingId) => $"{Findings}/{findingId:D}";

    private static RestRequest With(RestRequest request, CaseBody body) => request.AddStringBody(body.ToJson(), ContentType.Json);

    private static T Expect<T>(RestResponse response, HttpStatusCode expected, string sent)
    {
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"{sent}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(request.AddHeader("Authorization", $"Bearer {token}"), cancellationToken);
}
