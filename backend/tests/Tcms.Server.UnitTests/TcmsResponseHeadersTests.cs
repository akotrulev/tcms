using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Tcms.Server.UnitTests;

/// <summary>The headers every response leaves with, fired the way a server fires them: as the response starts.</summary>
[TestFixture]
public sealed class TcmsResponseHeadersTests
{
    private const string NoCache = "no-cache, no-store, max-age=0, must-revalidate";

    [TestCase("X-Content-Type-Options", "nosniff")]
    [TestCase("X-XSS-Protection", "0")]
    [TestCase("X-Frame-Options", "DENY")]
    [TestCase("Cache-Control", NoCache)]
    [TestCase("Pragma", "no-cache")]
    [TestCase("Expires", "0")]
    public async Task Should_WriteTheHeader_When_NoEndpointDid(string header, string value)
    {
        var headers = await StartedAsync(_ => { });

        Assert.That(headers[header].ToString(), Is.EqualTo(value));
    }

    [TestCase("Cache-Control")]
    [TestCase("Pragma")]
    [TestCase("Expires")]
    public async Task Should_AddNoCacheHeader_When_TheEndpointSetOneOfThem(string set)
    {
        var headers = await StartedAsync(response => response.Headers[set] = "own");

        Assert.That(
            new[] { "Cache-Control", "Pragma", "Expires" }.Where(headers.ContainsKey),
            Is.EqualTo(new[] { set }));
    }

    [Test]
    public async Task Should_AddNoCacheHeader_When_TheAnswerIsNotModified()
    {
        var headers = await StartedAsync(response => response.StatusCode = StatusCodes.Status304NotModified);

        Assert.That(headers.ContainsKey("Cache-Control"), Is.False);
    }

    [Test]
    public async Task Should_KeepTheEndpointsValue_When_ItSetASecurityHeader()
    {
        var headers = await StartedAsync(response => response.Headers.XFrameOptions = "SAMEORIGIN");

        Assert.That(headers.XFrameOptions.ToString(), Is.EqualTo("SAMEORIGIN"));
    }

    private static async Task<IHeaderDictionary> StartedAsync(Action<HttpResponse> endpoint)
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        var app = new ApplicationBuilder(services);
        app.UseTcmsResponseHeaders();
        app.Run(context =>
        {
            endpoint(context.Response);
            return Task.CompletedTask;
        });
        var response = new StartingResponse();
        var features = new FeatureCollection();
        features.Set<IHttpRequestFeature>(new HttpRequestFeature());
        features.Set<IHttpResponseFeature>(response);
        var context = new DefaultHttpContext(features);

        await app.Build()(context);
        await response.StartAsync();

        return context.Response.Headers;
    }

    /// <summary>The framework's response feature drops a callback: only a server keeps one to run as the response starts.</summary>
    private sealed class StartingResponse : HttpResponseFeature
    {
        private readonly Stack<(Func<object, Task> Callback, object State)> callbacks = new();

        public override void OnStarting(Func<object, Task> callback, object state) => callbacks.Push((callback, state));

        public async Task StartAsync()
        {
            while (callbacks.TryPop(out var next))
            {
                await next.Callback(next.State);
            }
        }
    }
}
