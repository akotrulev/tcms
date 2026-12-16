using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Ops;

/// <summary>
/// The default deployment reports itself healthy: <c>/actuator/health</c> answers <c>200</c> with <c>UP</c>, with no
/// credential. Ported from <c>backend/src/test/java/com/tcms/ops/HealthReportTest.java</c>.
/// </summary>
/// <remarks>
/// The Java test's subject was Spring's mail health contributor, which made a default install with no SMTP relay
/// report DOWN; its two bean assertions are Spring's and have no .NET subject — the .NET host registers one check,
/// the database as <c>tcms_app</c> (B3). What both backends must hold is the aggregate, run against each.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class HealthTests : BothBackendsTest
{
    [Test]
    public async Task Should_ReportUp_When_TheDefaultInstallIsAsked()
    {
        var health = await Api.Health.GetAsync(HttpStatusCode.OK, Cancellation);

        Assert.That(health.Status, Is.EqualTo("UP"), "a DOWN aggregate tells an orchestrator to restart a working instance");
    }
}
