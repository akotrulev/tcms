using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// The eight finding operations that record, complete, list, note and file a finding, as the bearer of <paramref name="token"/>. A raw call
/// answers whatever the server said; a typed one expects the contract's success status.
/// </summary>
public sealed class RecFindingClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(
        Guid projectId, IReadOnlyList<(string Name, string Value)> query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var request = new RestRequest(Project(projectId));
        foreach (var (name, value) in query)
        {
            request.AddQueryParameter(name, value);
        }

        return SendAsync(request, cancellationToken);
    }

    public async Task<FindingSummaryPage> ListAsync(
        Guid projectId, IReadOnlyList<(string Name, string Value)> query, CancellationToken cancellationToken) =>
        Expect<FindingSummaryPage>(
            await ListRawAsync(projectId, query, cancellationToken),
            HttpStatusCode.OK,
            $"GET {Project(projectId)} {string.Join('&', query.Select(pair => $"{pair.Name}={pair.Value}"))}");

    public Task<RestResponse> CreateRawAsync(
        Guid releaseId, CaseBody body, CancellationToken cancellationToken, string? idempotencyKey = null)
    {
        var request = With(new RestRequest(Release(releaseId), Method.Post), body);
        if (idempotencyKey is not null)
        {
            request.AddHeader("Idempotency-Key", idempotencyKey);
        }

        return SendAsync(request, cancellationToken);
    }

    public async Task<Finding> CreateAsync(Guid releaseId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<Finding>(
            await CreateRawAsync(releaseId, body, cancellationToken),
            HttpStatusCode.Created,
            $"POST {Release(releaseId)} {body.ToJson()}");

    public Task<RestResponse> GetRawAsync(Guid releaseId, Guid findingId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(One(releaseId, findingId)), cancellationToken);

    public async Task<Finding> GetAsync(Guid releaseId, Guid findingId, CancellationToken cancellationToken) =>
        Expect<Finding>(
            await GetRawAsync(releaseId, findingId, cancellationToken), HttpStatusCode.OK, $"GET {One(releaseId, findingId)}");

    public Task<RestResponse> UpdateRawAsync(
        Guid releaseId, Guid findingId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest(One(releaseId, findingId), Method.Put), body), cancellationToken);

    public async Task<Finding> UpdateAsync(
        Guid releaseId, Guid findingId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<Finding>(
            await UpdateRawAsync(releaseId, findingId, body, cancellationToken),
            HttpStatusCode.OK,
            $"PUT {One(releaseId, findingId)} {body.ToJson()}");

    public Task<RestResponse> AssignRawAsync(
        Guid releaseId, Guid findingId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest($"{One(releaseId, findingId)}/owner", Method.Put), body), cancellationToken);

    public async Task<Finding> AssignAsync(
        Guid releaseId, Guid findingId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<Finding>(
            await AssignRawAsync(releaseId, findingId, body, cancellationToken),
            HttpStatusCode.OK,
            $"PUT {One(releaseId, findingId)}/owner {body.ToJson()}");

    public Task<RestResponse> NoteRawAsync(
        Guid releaseId, Guid findingId, CaseBody body, CancellationToken cancellationToken) =>
        SendAsync(With(new RestRequest($"{One(releaseId, findingId)}/notes", Method.Post), body), cancellationToken);

    public async Task<FindingNote> NoteAsync(
        Guid releaseId, Guid findingId, CaseBody body, CancellationToken cancellationToken) =>
        Expect<FindingNote>(
            await NoteRawAsync(releaseId, findingId, body, cancellationToken),
            HttpStatusCode.Created,
            $"POST {One(releaseId, findingId)}/notes {body.ToJson()}");

    /// <summary>A finding file's bytes; a null <paramref name="range"/> sends no <c>Range</c> header.</summary>
    public Task<RestResponse> FileRawAsync(
        Guid releaseId, Guid findingId, Guid attachmentId, string? range, CancellationToken cancellationToken)
    {
        var request = new RestRequest(FilePath(releaseId, findingId, attachmentId)).AddOrUpdateHeader("Accept", "*/*");
        return SendAsync(range is null ? request : request.AddHeader("Range", range), cancellationToken);
    }

    public Task<RestResponse> RemoveFileRawAsync(
        Guid releaseId, Guid findingId, Guid attachmentId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest(File(releaseId, findingId, attachmentId), Method.Delete), cancellationToken);

    /// <summary>Where <c>getFindingFile</c> serves the file, which is what a finding's <c>Attachment.url</c> says.</summary>
    public static string FilePath(Guid releaseId, Guid findingId, Guid attachmentId) =>
        $"{File(releaseId, findingId, attachmentId)}/content";

    private static string Project(Guid projectId) => $"/api/v1/projects/{projectId:D}/findings";

    private static string Release(Guid releaseId) => $"/api/v1/releases/{releaseId:D}/findings";

    private static string One(Guid releaseId, Guid findingId) => $"{Release(releaseId)}/{findingId:D}";

    private static string File(Guid releaseId, Guid findingId, Guid attachmentId) =>
        $"{One(releaseId, findingId)}/attachments/{attachmentId:D}";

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
