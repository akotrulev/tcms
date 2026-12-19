using System.Net;
using RestSharp;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Ops;

/// <summary>
/// Spring's two probe groups, which the image's <c>HEALTHCHECK</c> and every deployment ask (plan 033 D3):
/// <c>/actuator/health/liveness</c> and <c>/readiness</c> answer <c>GET</c> and <c>HEAD</c> with no credential, and the
/// root body names them (plan 025 D34 measured it on Java).
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class HealthGroupTests : BothBackendsTest
{
    [TestCase("liveness")]
    [TestCase("readiness")]
    public async Task Should_ReportUp_When_AProbeGroupIsRead(string group)
    {
        var response = await Api.Health.ProbeRawAsync(group, Method.Get, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /actuator/health/{group}: {response.Content}");
        Assert.That(ApiClient.Deserialize<HealthReportDto>(response).Status, Is.EqualTo("UP"), group);
    }

    [TestCase("liveness")]
    [TestCase("readiness")]
    public async Task Should_AnswerOk_When_AProbeGroupIsAskedWithHead(string group)
    {
        var response = await Api.Health.ProbeRawAsync(group, Method.Head, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"HEAD /actuator/health/{group}");
    }

    [Test]
    public async Task Should_NameBothGroups_When_TheRootIsRead()
    {
        var health = await Api.Health.GetAsync(HttpStatusCode.OK, Cancellation);

        Assert.That(health.Groups, Is.EqualTo(new[] { "liveness", "readiness" }));
    }
}
