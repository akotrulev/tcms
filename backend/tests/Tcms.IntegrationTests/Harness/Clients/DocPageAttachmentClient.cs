using System.Net;
using System.Text;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/projects/{projectId}/doc-pages/{pageId}/attachments</c>: the files a documentation page holds (plan 029 Q1).</summary>
public sealed class DocPageAttachmentClient(ApiClient api, string token)
{
    /// <summary>One multipart <c>file</c> part of <paramref name="bytes"/>; a null <paramref name="contentType"/> sends the part with no type at all.</summary>
    public Task<RestResponse> AttachRawAsync(
        Guid projectId, Guid pageId, string filename, string? contentType, byte[] bytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        var request = new RestRequest(Attachments(projectId, pageId), Method.Post);
        return SendAsync(
            contentType is null ? WithoutPartType(request, filename, bytes) : request.AddFile("file", bytes, filename, contentType),
            cancellationToken);
    }

    /// <summary>One multipart <c>file</c> part read from <paramref name="content"/> as it is sent (plan 035 Q1).</summary>
    public Task<RestResponse> AttachStreamRawAsync(
        Guid projectId, Guid pageId, string filename, Stream content, CancellationToken cancellationToken) =>
        SendAsync(
            new RestRequest(Attachments(projectId, pageId), Method.Post)
                .Carrying(StreamedContent.FileForm(filename, "application/octet-stream", content)),
            cancellationToken);

    /// <summary>Attaches the text file <c>hello</c> as <paramref name="filename"/>; the upload must answer <c>201</c>.</summary>
    public async Task<Attachment> AttachAsync(Guid projectId, Guid pageId, string filename, CancellationToken cancellationToken)
    {
        var response = await AttachRawAsync(projectId, pageId, filename, "text/plain", Encoding.UTF8.GetBytes("hello"), cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST …/doc-pages/{pageId}/attachments {filename}: {response.Content}");
        return ApiClient.Deserialize<Attachment>(response);
    }

    public Task<RestResponse> RemoveRawAsync(Guid projectId, Guid pageId, Guid attachmentId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"{Attachments(projectId, pageId)}/{attachmentId:D}", Method.Delete), cancellationToken);

    public Task<RestResponse> ContentRawAsync(Guid projectId, Guid pageId, Guid attachmentId, CancellationToken cancellationToken) =>
        SendAsync(
            new RestRequest($"{Attachments(projectId, pageId)}/{attachmentId:D}/content").AddOrUpdateHeader("Accept", "*/*"),
            cancellationToken);

    private static string Attachments(Guid projectId, Guid pageId) => $"/api/v1/projects/{projectId:D}/doc-pages/{pageId:D}/attachments";

    /// <summary>RestSharp fills in a type for a part whose type is null; a client that sends none has to be written out by hand.</summary>
    private static RestRequest WithoutPartType(RestRequest request, string filename, byte[] bytes)
    {
        const string boundary = "tcms-no-part-type";
        var head = Encoding.UTF8.GetBytes($"--{boundary}\r\nContent-Disposition: form-data; name=\"file\"; filename=\"{filename}\"\r\n\r\n");
        var tail = Encoding.UTF8.GetBytes($"\r\n--{boundary}--\r\n");
        return request.AddBody(head.Concat(bytes).Concat(tail).ToArray(), $"multipart/form-data; boundary={boundary}");
    }

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
}
