using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tcms.Server.UnitTests;

[TestFixture]
public sealed class TcmsExceptionHandlerTests
{
    private const string Secret = "relation \"app_user\" violates constraint app_user_email_key";

    private static readonly TcmsExceptionHandler Handler = new(NullLogger<TcmsExceptionHandler>.Instance);

    [Test]
    public async Task Should_Answer500WithoutTheMessage_When_TheExceptionIsUnhandled()
    {
        var httpContext = Context("0HN7REQUEST:00000001");

        var handled = await Handler.TryHandleAsync(httpContext, new InvalidOperationException(Secret), CancellationToken.None);

        var body = Body(httpContext);
        Assert.Multiple(() =>
        {
            Assert.That(handled, Is.True);
            Assert.That(httpContext.Response.StatusCode, Is.EqualTo(500));
            Assert.That(body, Does.Not.Contain("app_user"));
            Assert.That(body, Does.Contain("trace id 0HN7REQUEST:00000001"));
        });
    }

    [Test]
    public async Task Should_NameTheActivityTraceId_When_ARequestIsTraced()
    {
        using var activity = new Activity("request").SetIdFormat(ActivityIdFormat.W3C).Start();
        var httpContext = Context("0HN7REQUEST:00000002");

        await Handler.TryHandleAsync(httpContext, new InvalidOperationException(Secret), CancellationToken.None);

        Assert.That(Body(httpContext), Does.Contain($"trace id {activity.TraceId.ToHexString()}"));
    }

    [Test]
    public async Task Should_AnswerTheContainerProblem_When_TheFrameworkCouldNotReadTheRequest()
    {
        var httpContext = Context("0HN7REQUEST:00000003");

        await Handler.TryHandleAsync(
            httpContext, new BadHttpRequestException("Expected a JSON body.", 415), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(httpContext.Response.StatusCode, Is.EqualTo(415));
            Assert.That(Body(httpContext), Does.Contain("\"title\":\"Unsupported content type\""));
        });
    }

    private static DefaultHttpContext Context(string traceIdentifier) =>
        new() { TraceIdentifier = traceIdentifier, Response = { Body = new MemoryStream() } };

    private static string Body(HttpContext httpContext)
    {
        httpContext.Response.Body.Position = 0;
        return new StreamReader(httpContext.Response.Body).ReadToEnd();
    }
}
