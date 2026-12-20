using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>PUT /api/v1/upload-links/{token}</c>, sent with no credential: the link is the credential (plan 035 Q1). The path is the
/// one in the link the server issued.
/// </summary>
public sealed class UploadLinkClient(ApiClient api)
{
    /// <summary>
    /// The raw body under <paramref name="contentType"/>, named by <c>X-Filename</c> percent-encoded (plan 035 D15); a null
    /// name or type sends no such header.
    /// </summary>
    public Task<RestResponse> SendRawAsync(
        string url, string? filename, string? contentType, Stream content, CancellationToken cancellationToken)
    {
        var request = new RestRequest(new Uri(url).PathAndQuery, Method.Put).Carrying(StreamedContent.Of(content, contentType));
        return api.ExecuteAsync(
            filename is null ? request : request.AddHeader("X-Filename", Uri.EscapeDataString(filename)), cancellationToken);
    }

    public async Task<RestResponse> SendRawAsync(
        string url, string? filename, string? contentType, byte[] bytes, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream(bytes, writable: false);
        return await SendRawAsync(url, filename, contentType, content, cancellationToken);
    }

    /// <summary>Sends <paramref name="bytes"/>, which must answer <c>201</c>.</summary>
    public async Task<Attachment> SendAsync(
        string url, string filename, string? contentType, byte[] bytes, CancellationToken cancellationToken)
    {
        var response = await SendRawAsync(url, filename, contentType, bytes, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"PUT the upload link with {filename}: {response.Content}");
        return ApiClient.Deserialize<Attachment>(response);
    }
}
