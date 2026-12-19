using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Tcms.Server.UnitTests;

[TestFixture]
public sealed class HealthEndpointTests
{
    private const string UnreachableDatabase =
        "--ConnectionStrings:App=Host=127.0.0.1;Port=1;Database=tcms;Username=tcms_app;Timeout=2";

    [TestCase(HealthStatus.Healthy, "{\"status\":\"UP\"}")]
    [TestCase(HealthStatus.Degraded, "{\"status\":\"UP\"}")]
    [TestCase(HealthStatus.Unhealthy, "{\"status\":\"DOWN\"}")]
    public async Task Should_AnswerTheActuatorBody_When_TheReportIsWritten(HealthStatus status, string expected)
    {
        var httpContext = new DefaultHttpContext { Response = { Body = new MemoryStream() } };

        await HealthEndpoint.WriteAsync(httpContext, Report(status));

        Assert.That(await BodyAsync(httpContext), Is.EqualTo(expected));
    }

    [TestCase(HealthStatus.Healthy, "UP")]
    [TestCase(HealthStatus.Unhealthy, "DOWN")]
    public async Task Should_NameTheProbeGroups_When_TheRootReportIsWritten(HealthStatus status, string expected)
    {
        var httpContext = new DefaultHttpContext { Response = { Body = new MemoryStream() } };

        await HealthEndpoint.WriteRootAsync(httpContext, Report(status));

        Assert.That(
            await BodyAsync(httpContext),
            Is.EqualTo($$"""{"status":"{{expected}}","groups":["liveness","readiness"]}"""));
    }

    /// <summary>Plan 033 D3: a deployment that restarts on liveness must not restart on a database outage.</summary>
    [TestCase("/actuator/health", 503, "DOWN")]
    [TestCase("/actuator/health/liveness", 200, "UP")]
    [TestCase("/actuator/health/readiness", 503, "DOWN")]
    public async Task Should_AskTheDatabaseOnlyWhereTheGroupDoes_When_TheDatabaseIsUnreachable(
        string path, int statusCode, string status)
    {
        await using var app = await TcmsApp.BuildAsync([UnreachableDatabase], CancellationToken.None);
        var endpoint = RouteTable.Endpoints(app).Single(candidate => candidate.RoutePattern.RawText == path);
        await using var scope = app.Services.CreateAsyncScope();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider, Response = { Body = new MemoryStream() } };

        await endpoint.RequestDelegate!(httpContext);

        using var body = JsonDocument.Parse(await BodyAsync(httpContext));
        Assert.Multiple(() =>
        {
            Assert.That(httpContext.Response.StatusCode, Is.EqualTo(statusCode));
            Assert.That(body.RootElement.GetProperty("status").GetString(), Is.EqualTo(status));
        });
    }

    private static HealthReport Report(HealthStatus status) =>
        new(new Dictionary<string, HealthReportEntry>(), status, TimeSpan.Zero);

    private static async Task<string> BodyAsync(HttpContext httpContext)
    {
        httpContext.Response.Body.Position = 0;
        return await new StreamReader(httpContext.Response.Body).ReadToEndAsync();
    }
}
