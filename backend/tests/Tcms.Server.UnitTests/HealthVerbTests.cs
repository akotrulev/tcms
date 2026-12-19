using System.Net;
using Microsoft.Extensions.Time.Testing;
using Tcms.Server.Verbs;

namespace Tcms.Server.UnitTests;

[TestFixture]
public sealed class HealthVerbTests
{
    [Test]
    public async Task Should_ExitZeroAndWriteNothing_When_TheServerAnswersUp()
    {
        using var server = StubServer.Answering(HttpStatusCode.OK, """{"status":"UP"}""");

        var (exitCode, error) = await RunAsync(server, []);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(0));
            Assert.That(error, Is.Empty);
        });
    }

    [TestCase(null, "http://127.0.0.1:8080/actuator/health/readiness")]
    [TestCase("", "http://127.0.0.1:8080/actuator/health/readiness")]
    [TestCase("9090", "http://127.0.0.1:9090/actuator/health/readiness")]
    [TestCase(" 9090 ; 9091", "http://127.0.0.1:9090/actuator/health/readiness")]
    [TestCase(";9091", "http://127.0.0.1:9091/actuator/health/readiness")]
    [TestCase("0", "http://127.0.0.1:8080/actuator/health/readiness")]
    [TestCase("70000", "http://127.0.0.1:8080/actuator/health/readiness")]
    [TestCase("http", "http://127.0.0.1:8080/actuator/health/readiness")]
    public async Task Should_AskReadinessOnTheFirstHttpPort_When_NoUrlIsGiven(string? httpPorts, string expected)
    {
        using var server = StubServer.Answering(HttpStatusCode.OK, """{"status":"UP"}""");

        await RunAsync(server, [], httpPorts);

        Assert.That(server.Requests, Is.EqualTo(new[] { $"GET {expected}" }));
    }

    [TestCase("http://backend:9000/actuator/health")]
    [TestCase("https://tcms.example.test/actuator/health/liveness")]
    public async Task Should_AskTheGivenUrl_When_UrlIsGiven(string url)
    {
        using var server = StubServer.Answering(HttpStatusCode.OK, """{"status":"UP"}""");

        await RunAsync(server, [$"--url={url}"], "9090");

        Assert.That(server.Requests, Is.EqualTo(new[] { $"GET {url}" }));
    }

    [TestCase(HttpStatusCode.ServiceUnavailable, """{"status":"DOWN"}""", "answered 503 without being UP.")]
    [TestCase(HttpStatusCode.ServiceUnavailable, """{"status":"UP"}""", "answered 503 without being UP.")]
    [TestCase(HttpStatusCode.OK, """{"status":"DOWN"}""", "answered 200 without being UP.")]
    [TestCase(HttpStatusCode.OK, """{"status":1}""", "answered 200 without being UP.")]
    [TestCase(HttpStatusCode.OK, """{}""", "answered 200 without being UP.")]
    [TestCase(HttpStatusCode.OK, """["UP"]""", "answered 200 without being UP.")]
    [TestCase(HttpStatusCode.OK, "<html></html>", "answered a body that is not JSON.")]
    [TestCase(HttpStatusCode.OK, "", "answered a body that is not JSON.")]
    public async Task Should_ExitOneSayingWhy_When_TheAnswerIsNotUp(HttpStatusCode status, string body, string why)
    {
        using var server = StubServer.Answering(status, body);

        var (exitCode, error) = await RunAsync(server, []);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(1));
            Assert.That(error, Is.EqualTo($"health: http://127.0.0.1:8080/actuator/health/readiness {why}{Environment.NewLine}"));
        });
    }

    [Test]
    public async Task Should_ExitOneSayingWhy_When_TheConnectionIsRefused()
    {
        using var server = new StubServer((_, _) => throw new HttpRequestException("Connection refused"));

        var (exitCode, error) = await RunAsync(server, []);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(1));
            Assert.That(error, Does.EndWith($"failed: Connection refused{Environment.NewLine}"));
        });
    }

    [Test]
    public async Task Should_ExitOne_When_NoAnswerArrivesWithinThreeSeconds()
    {
        var time = new FakeTimeProvider();
        using var server = StubServer.Silent();
        await using var error = new StringWriter();
        var run = new HealthVerb(server, null, time, error).RunAsync([], CancellationToken.None);

        time.Advance(TimeSpan.FromMilliseconds(2999));
        var finishedEarly = run.IsCompleted;
        time.Advance(TimeSpan.FromMilliseconds(1));
        var exitCode = await run.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Multiple(() =>
        {
            Assert.That(finishedEarly, Is.False);
            Assert.That(exitCode, Is.EqualTo(1));
            Assert.That(error.ToString(), Does.EndWith($"did not answer within 3 s.{Environment.NewLine}"));
        });
    }

    [Test]
    public void Should_Cancel_When_TheCallerCancels()
    {
        using var server = StubServer.Silent();
        using var cancellation = new CancellationTokenSource();
        var verb = new HealthVerb(server, null, new FakeTimeProvider(), TextWriter.Null);

        Assert.That(
            async () =>
            {
                var run = verb.RunAsync([], cancellation.Token);
                await cancellation.CancelAsync();
                await run;
            },
            Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public async Task Should_LeaveOutTheCredentials_When_TheFailedUrlCarriesThem()
    {
        using var server = StubServer.Answering(HttpStatusCode.ServiceUnavailable, """{"status":"DOWN"}""");

        var (_, error) = await RunAsync(server, ["--url=http://probe:secret@backend/actuator/health"]);

        Assert.That(error, Does.StartWith("health: http://backend/actuator/health answered"));
    }

    [TestCase("--url=")]
    [TestCase("--url=/actuator/health")]
    [TestCase("--url=backend:8080")]
    [TestCase("--url=ftp://backend/actuator/health")]
    [TestCase("--url")]
    [TestCase("http://backend/actuator/health")]
    [TestCase("--verbose")]
    public async Task Should_ExitTwoAskingNothing_When_TheArgumentIsNotAHttpUrlOption(string argument)
    {
        using var server = StubServer.Answering(HttpStatusCode.OK, """{"status":"UP"}""");

        var (exitCode, error) = await RunAsync(server, [argument]);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(2));
            Assert.That(error, Is.EqualTo($"Usage: health [--url=<http or https url>]{Environment.NewLine}"));
            Assert.That(server.Requests, Is.Empty);
        });
    }

    [Test]
    public async Task Should_ExitTwo_When_UrlIsGivenTwice()
    {
        using var server = StubServer.Answering(HttpStatusCode.OK, """{"status":"UP"}""");

        var (exitCode, _) = await RunAsync(server, ["--url=http://a/", "--url=http://b/"]);

        Assert.That(exitCode, Is.EqualTo(2));
    }

    [Test]
    public void Should_UseNoProxyAndFollowNoRedirect_When_TheHandlerIsCreated()
    {
        using var handler = HealthVerb.CreateHandler();

        Assert.Multiple(() =>
        {
            Assert.That(handler.UseProxy, Is.False);
            Assert.That(handler.AllowAutoRedirect, Is.False);
        });
    }

    private static async Task<(int ExitCode, string Error)> RunAsync(
        StubServer server, IReadOnlyList<string> arguments, string? httpPorts = null)
    {
        await using var error = new StringWriter();
        var exitCode = await new HealthVerb(server, httpPorts, new FakeTimeProvider(), error)
            .RunAsync(arguments, CancellationToken.None);
        return (exitCode, error.ToString());
    }

    private sealed class StubServer(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        public static StubServer Answering(HttpStatusCode status, string body) =>
            new((_, _) => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) }));

        public static StubServer Silent() =>
            new((_, cancellationToken) => new TaskCompletionSource<HttpResponseMessage>().Task.WaitAsync(cancellationToken));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add($"{request.Method} {request.RequestUri}");
            return respond(request, cancellationToken);
        }
    }
}
