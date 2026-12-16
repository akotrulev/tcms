using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Tcms.Server.UnitTests;

[TestFixture]
public sealed class HealthEndpointTests
{
    [TestCase(HealthStatus.Healthy, "{\"status\":\"UP\"}")]
    [TestCase(HealthStatus.Degraded, "{\"status\":\"UP\"}")]
    [TestCase(HealthStatus.Unhealthy, "{\"status\":\"DOWN\"}")]
    public async Task Should_AnswerTheActuatorBody_When_TheReportIsWritten(HealthStatus status, string expected)
    {
        var httpContext = new DefaultHttpContext { Response = { Body = new MemoryStream() } };

        await HealthEndpoint.WriteAsync(httpContext, new HealthReport(new Dictionary<string, HealthReportEntry>(), status, TimeSpan.Zero));

        httpContext.Response.Body.Position = 0;
        Assert.That(await new StreamReader(httpContext.Response.Body).ReadToEndAsync(), Is.EqualTo(expected));
    }
}
