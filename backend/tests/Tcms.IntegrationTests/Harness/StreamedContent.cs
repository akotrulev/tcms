using System.Net.Http.Headers;
using RestSharp;
using RestSharp.Interceptors;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A request body written as <see cref="HttpContent"/> rather than through RestSharp's parameters, for what those cannot send:
/// a raw body from a stream, a part whose type carries parameters, and a part with no type at all (plan 035 Q1). The request
/// still goes through <see cref="ApiClient"/>, so it keeps its trace id and answers a <see cref="RestResponse"/>.
/// </summary>
public static class StreamedContent
{
    /// <summary><paramref name="content"/> under exactly <paramref name="contentType"/>; a null type sends none.</summary>
    public static StreamContent Of(Stream content, string? contentType)
    {
        var part = new StreamContent(content);
        if (contentType is not null)
        {
            part.Headers.TryAddWithoutValidation("Content-Type", contentType);
        }

        return part;
    }

    /// <summary>A multipart form of one <c>file</c> part.</summary>
    public static MultipartFormDataContent FileForm(string filename, string? contentType, Stream content) =>
        new() { { Of(content, contentType), "file", filename } };

    /// <summary>Sends <paramref name="content"/> as <paramref name="request"/>'s body.</summary>
    public static RestRequest Carrying(this RestRequest request, HttpContent content)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Interceptors = [new BodyInterceptor(content)];
        return request;
    }

    private sealed class BodyInterceptor(HttpContent content) : Interceptor
    {
        public override ValueTask BeforeHttpRequest(HttpRequestMessage requestMessage, CancellationToken cancellationToken)
        {
            requestMessage.Content = content;
            return ValueTask.CompletedTask;
        }
    }
}
