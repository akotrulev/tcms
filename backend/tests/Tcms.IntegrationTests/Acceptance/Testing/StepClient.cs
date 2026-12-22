using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// The production mark, the smoke test with its files and the close, as the bearer of <paramref name="token"/> (<c>string.Empty</c> for
/// nobody). A raw call answers whatever the server said; a typed one expects the operation's success status.
/// </summary>
public sealed class StepClient(ApiClient api, string token)
{
    public Task<RestResponse> MarkRawAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest(Production(releaseId), Method.Put), body), cancellationToken);

    public async Task<ReleaseStepResult> MarkAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<ReleaseStepResult>(
            await MarkRawAsync(releaseId, body, cancellationToken), HttpStatusCode.OK, $"PUT {Production(releaseId)} {body.ToJson()}");

    public Task<RestResponse> UnmarkRawAsync(Guid releaseId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Production(releaseId), Method.Delete), cancellationToken);

    public async Task<ReleaseContents> UnmarkAsync(Guid releaseId, CancellationToken cancellationToken) =>
        Expect<ReleaseContents>(
            await UnmarkRawAsync(releaseId, cancellationToken), HttpStatusCode.OK, $"DELETE {Production(releaseId)}");

    public Task<RestResponse> CloseRawAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest(Close(releaseId), Method.Post), body), cancellationToken);

    public async Task<ReleaseStepResult> CloseAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<ReleaseStepResult>(
            await CloseRawAsync(releaseId, body, cancellationToken), HttpStatusCode.OK, $"POST {Close(releaseId)} {body.ToJson()}");

    public Task<RestResponse> SmokeListRawAsync(Guid releaseId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(Smoke(releaseId)), cancellationToken);

    public async Task<IReadOnlyList<SmokeTest>> SmokeListAsync(Guid releaseId, CancellationToken cancellationToken) =>
        Expect<List<SmokeTest>>(await SmokeListRawAsync(releaseId, cancellationToken), HttpStatusCode.OK, $"GET {Smoke(releaseId)}");

    public Task<RestResponse> SmokeRawAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest(Smoke(releaseId), Method.Post), body), cancellationToken);

    public async Task<SmokeTest> SmokeAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<SmokeTest>(
            await SmokeRawAsync(releaseId, body, cancellationToken), HttpStatusCode.Created, $"POST {Smoke(releaseId)} {body.ToJson()}");

    /// <summary>A smoke test file's bytes; a null <paramref name="range"/> sends no <c>Range</c> header.</summary>
    public Task<RestResponse> FileRawAsync(
        Guid releaseId, Guid checkId, Guid attachmentId, string? range, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"{File(releaseId, checkId, attachmentId)}/content").AddOrUpdateHeader("Accept", "*/*");
        return SendAsync(range is null ? request : request.AddHeader("Range", range), cancellationToken);
    }

    public Task<RestResponse> RemoveFileRawAsync(
        Guid releaseId, Guid checkId, Guid attachmentId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(File(releaseId, checkId, attachmentId), Method.Delete), cancellationToken);

    private static string Production(Guid releaseId) => $"/api/v1/releases/{releaseId:D}/production";

    private static string Close(Guid releaseId) => $"/api/v1/releases/{releaseId:D}/close";

    private static string Smoke(Guid releaseId) => $"/api/v1/releases/{releaseId:D}/smoke-tests";

    private static string File(Guid releaseId, Guid checkId, Guid attachmentId) =>
        $"{Smoke(releaseId)}/{checkId:D}/attachments/{attachmentId:D}";

    private static RestRequest With(RestRequest request, CaseBody body) => request.AddStringBody(body.ToJson(), ContentType.Json);

    private static T Expect<T>(RestResponse response, HttpStatusCode expected, string sent)
    {
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"{sent}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
}
