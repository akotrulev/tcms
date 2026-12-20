using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// An issue's files — <c>/api/v1/issues/{key}/attachments</c> — and its upload links, as the bearer of <paramref name="token"/>
/// (plan 035 Q1).
/// </summary>
public sealed class IssueFileClient(ApiClient api, string token)
{
    public Task<RestResponse> AttachRawAsync(string key, IReadOnlyList<Guid> draftIds, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest(Files(key), Method.Post)
                .AddStringBody(new CaseBody().With("draftIds", draftIds).ToJson(), ContentType.Json)),
            cancellationToken);

    /// <summary>Claims <paramref name="draftIds"/>, which must answer <c>200</c>.</summary>
    public async Task<Issue> AttachAsync(string key, IReadOnlyList<Guid> draftIds, CancellationToken cancellationToken)
    {
        var response = await AttachRawAsync(key, draftIds, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"POST {Files(key)}: {response.Content}");
        return ApiClient.Deserialize<Issue>(response);
    }

    public Task<RestResponse> RemoveRawAsync(string key, Guid attachmentId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"{Files(key)}/{attachmentId:D}", Method.Delete)), cancellationToken);

    /// <summary>The file's bytes; a null <paramref name="range"/> sends no <c>Range</c> header.</summary>
    public Task<RestResponse> ContentRawAsync(string key, Guid attachmentId, string? range, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"{Files(key)}/{attachmentId:D}/content").AddOrUpdateHeader("Accept", "*/*");
        return api.ExecuteAsync(Authorized(range is null ? request : request.AddHeader("Range", range)), cancellationToken);
    }

    public Task<RestResponse> LinkRawAsync(string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/issues/{key}/upload-links", Method.Post)), cancellationToken);

    /// <summary>A one-time upload link, which must answer <c>201</c>.</summary>
    public async Task<UploadLink> LinkAsync(string key, CancellationToken cancellationToken)
    {
        var response = await LinkRawAsync(key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST /api/v1/issues/{key}/upload-links: {response.Content}");
        return ApiClient.Deserialize<UploadLink>(response);
    }

    private static string Files(string key) => $"/api/v1/issues/{key}/attachments";

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
