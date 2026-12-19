using System.Net;
using System.Text;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>
/// The far side of an outbound call: answers by request path, records what was sent. A handler, not an
/// <see cref="HttpClient"/> double — the client under test is the real one, over this transport.
/// </summary>
internal sealed class StubHttp : HttpMessageHandler, IHttpClientFactory
{
    private readonly Dictionary<string, Func<HttpRequestMessage, HttpResponseMessage>> routes = new(StringComparer.Ordinal);

    public List<(HttpMethod Method, Uri Uri, string? Authorization, string? Body)> Sent { get; } = [];

    public int CallsTo(string path) => Sent.Count(call => call.Uri.AbsolutePath == path);

    public StubHttp Json(string path, string json, HttpStatusCode status = HttpStatusCode.OK) =>
        On(path, _ => new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });

    public StubHttp Unreachable(string path) => On(path, _ => throw new HttpRequestException("connection refused"));

    public StubHttp On(string path, Func<HttpRequestMessage, HttpResponseMessage> answer)
    {
        routes[path] = answer;
        return this;
    }

    public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri ?? throw new InvalidOperationException("A request without a URI.");
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Sent.Add((request.Method, uri, request.Headers.Authorization?.ToString(), body));
        return routes.TryGetValue(uri.AbsolutePath, out var answer) ? answer(request) : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}
