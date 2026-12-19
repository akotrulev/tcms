using System.Net;
using System.Text;

namespace Tcms.Integration.UnitTests;

/// <summary>What stands behind the <c>tracker</c> client: it records what was sent and answers what the test says.</summary>
internal sealed class StubHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage>> answers = new();

    public List<Sent> Requests { get; } = [];

    public StubHandler Answers(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        Answers(() => new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });

    public StubHandler Answers(Func<HttpResponseMessage> answer)
    {
        answers.Enqueue(answer);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(new Sent(
            request.Method,
            request.RequestUri?.AbsoluteUri ?? string.Empty,
            request.Headers.Authorization?.ToString(),
            request.Content?.Headers.ContentType?.MediaType,
            request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken)));
        return answers.Dequeue()();
    }

    public sealed record Sent(HttpMethod Method, string Url, string? Authorization, string? ContentType, string? Body);
}
