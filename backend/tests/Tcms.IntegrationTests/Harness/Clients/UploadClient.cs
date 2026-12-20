using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/projects/{projectId}/uploads</c>: a draft file, as the bearer of <paramref name="token"/> (plan 035 Q1).</summary>
public sealed class UploadClient(ApiClient api, string token)
{
    public Task<RestResponse> DraftRawAsync(
        Guid projectId, string filename, string? contentType, Stream content, CancellationToken cancellationToken)
    {
        var request = new RestRequest(Uploads(projectId), Method.Post)
            .Carrying(StreamedContent.FileForm(filename, contentType, content));
        return api.ExecuteAsync(Authorized(request), cancellationToken);
    }

    /// <summary>Uploads <paramref name="bytes"/>, which must answer <c>201</c>.</summary>
    public async Task<Attachment> DraftAsync(
        Guid projectId, string filename, string? contentType, byte[] bytes, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream(bytes, writable: false);
        var response = await DraftRawAsync(projectId, filename, contentType, content, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST {Uploads(projectId)} {filename}: {response.Content}");
        return ApiClient.Deserialize<Attachment>(response);
    }

    private static string Uploads(Guid projectId) => $"/api/v1/projects/{projectId:D}/uploads";

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
