using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// The finding operations these tests set their findings up with (record, log, close) and the finding's own reads, on one release as the
/// bearer of <paramref name="token"/>. Each typed call expects the contract's success status.
/// </summary>
public sealed class ReadFindingClient(ApiClient api, string token, Guid releaseId)
{
    public async Task<Finding> RecordAsync(Guid runId, CaseBody report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        var body = report.Copy().With("runId", runId);
        return Expect<Finding>(
            await SendAsync(With(new RestRequest(Findings(), Method.Post), body), cancellationToken),
            HttpStatusCode.Created,
            $"POST {Findings()} {body.ToJson()}");
    }

    public async Task<Finding> GetAsync(Guid findingId, CancellationToken cancellationToken) =>
        Expect<Finding>(
            await SendAsync(new RestRequest(One(findingId)), cancellationToken), HttpStatusCode.OK, $"GET {One(findingId)}");

    public async Task<Finding> LogAsync(Guid findingId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Expect<Finding>(
            await SendAsync(With(new RestRequest($"{One(findingId)}/log", Method.Post), body), cancellationToken),
            HttpStatusCode.OK,
            $"POST {One(findingId)}/log {body.ToJson()}");
    }

    public async Task<Finding> CloseAsync(Guid findingId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Expect<Finding>(
            await SendAsync(With(new RestRequest($"{One(findingId)}/closure", Method.Put), body), cancellationToken),
            HttpStatusCode.OK,
            $"PUT {One(findingId)}/closure {body.ToJson()}");
    }

    /// <summary>A finding file's bytes.</summary>
    public Task<RestResponse> FileRawAsync(Guid findingId, Guid attachmentId, CancellationToken cancellationToken) =>
        SendAsync(
            new RestRequest(FilePath(findingId, attachmentId)).AddOrUpdateHeader("Accept", "*/*"), cancellationToken);

    /// <summary>Where <c>getFindingFile</c> serves the file, which is what a finding's <c>Attachment.url</c> says.</summary>
    public string FilePath(Guid findingId, Guid attachmentId) => $"{One(findingId)}/attachments/{attachmentId:D}/content";

    private string Findings() => $"/api/v1/releases/{releaseId:D}/findings";

    private string One(Guid findingId) => $"{Findings()}/{findingId:D}";

    private static RestRequest With(RestRequest request, CaseBody body) => request.AddStringBody(body.ToJson(), ContentType.Json);

    private static T Expect<T>(RestResponse response, HttpStatusCode expected, string sent)
    {
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"{sent}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(request.AddHeader("Authorization", $"Bearer {token}"), cancellationToken);
}
