using System.Net;
using System.Text;

namespace Tcms.Tracker.UnitTests.Imports;

/// <summary>
/// The source system, standing behind the named import client: it records what was sent and answers by a fragment of the
/// URL, so a request nobody expected fails the test by name.
/// </summary>
internal sealed class StubSource : HttpMessageHandler
{
    private readonly List<(string Fragment, Func<HttpResponseMessage> Answer)> routes = [];

    public List<Sent> Requests { get; } = [];

    /// <summary>The first route whose fragment the URL contains wins, so name the narrower one first.</summary>
    public StubSource Answers(string fragment, string json, HttpStatusCode status = HttpStatusCode.OK) =>
        Answers(fragment, () => new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });

    public StubSource Answers(string fragment, Func<HttpResponseMessage> answer)
    {
        routes.Add((fragment, answer));
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri?.AbsoluteUri ?? string.Empty;
        Requests.Add(new Sent(
            request.Method,
            url,
            request.Headers.Authorization?.ToString(),
            request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken)));
        return routes.FirstOrDefault(route => url.Contains(route.Fragment, StringComparison.Ordinal)).Answer?.Invoke()
            ?? throw new InvalidOperationException($"No answer was set up for {request.Method} {url}.");
    }

    public sealed record Sent(HttpMethod Method, string Url, string? Authorization, string? Body);
}
