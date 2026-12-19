using System.Net;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Reporting.Analytics;

/// <summary>
/// The three delivery analytics against real rows, real row-level security and a real gate: another company's issues are not
/// in the answer. Ported from <c>backend/src/test/java/com/tcms/reporting/analytics/AnalyticsIsolationTest.java</c>.
/// </summary>
[Category("BothBackends")]
public sealed class AnalyticsIsolationTests : BothBackendsTest
{
    private AnalyticsIsolationWorld World { get; set; } = null!;

    private AnalyticsClient Dana { get; set; } = null!;

    private AnalyticsClient Anonymous => Api.Analytics(string.Empty);

    [SetUp]
    public async Task SeedTheDelivery()
    {
        World = await new AnalyticsIsolationSeeder(Seed).SeedAsync(TargetNow, Cancellation);
        Dana = Api.Analytics(await IssuedSessionAsync(World.Dana, World.Acme));
    }

    [Test]
    public async Task Should_CountLateScopeApart_When_TheBurnUpIsRead()
    {
        var report = await Dana.BurnUpAsync(World.Project, World.Release, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(report.ReleaseVersion, Is.EqualTo("2.4"));
            Assert.That(report.CountedTotal, Is.EqualTo(3));
            Assert.That(report.DoneTotal, Is.EqualTo(1));
            Assert.That(report.ScopeAddedAfterCreation, Is.EqualTo(1));
            Assert.That(report.Sufficiency.Sufficient, Is.True);
            Assert.That(report.Points.Select(point => point.TotalScope).FirstOrDefault(), Is.EqualTo(2));
            Assert.That(report.Points.Select(point => point.TotalScope).LastOrDefault(), Is.EqualTo(3));
        });
    }

    [Test]
    public async Task Should_Answer404_When_TheReleaseIsAskedInAnotherCompanysProject()
    {
        var response = await Dana.BurnUpRawAsync(World.RivalProject, World.Release, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Should_CountOnlyThisCompanysCompletions_When_CycleTimeIsRead()
    {
        var report = await Dana.CycleTimeAsync(World.Project, 180, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(report.MeasuredFrom.ToString(), Is.EqualTo("CREATED"));
            Assert.That(report.WindowDays, Is.EqualTo(180));
            Assert.That(report.Sufficiency.IssuesConsidered, Is.EqualTo(1));
            Assert.That(report.Sufficiency.Sufficient, Is.False);
            Assert.That(report.Bands.Select(band => band.TypeName).FirstOrDefault(), Is.EqualTo("Story"));
        });
    }

    [Test]
    public async Task Should_ServeOnePointPerWeekWithFourBands_When_TheFlowIsRead()
    {
        var report = await Dana.FlowAsync(World.Project, 8, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(report.WindowWeeks, Is.EqualTo(8));
            Assert.That(report.Points, Has.Count.EqualTo(8));
            Assert.That(report.Points.Select(point => point.BeforeCurrentStatus).LastOrDefault(), Is.Zero);
            Assert.That(report.Points.Select(point => point.Done).LastOrDefault(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_Answer400OnTheWindow_When_TheContractDoesNotOfferIt()
    {
        var response = await Dana.CycleTimeRawAsync(World.Project, 45, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "days"), Is.Not.Empty);
    }

    [Test]
    public async Task Should_Answer404_When_TheProjectIsNotVisible()
    {
        var cycleTime = await Dana.CycleTimeRawAsync(World.RivalProject, null, Cancellation);
        var flow = await Dana.FlowRawAsync(World.RivalProject, null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(cycleTime.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), cycleTime.Content);
            Assert.That(flow.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), flow.Content);
        });
    }

    [Test]
    public async Task Should_Answer401_When_TheBurnUpCarriesNoToken()
    {
        var response = await Anonymous.BurnUpRawAsync(World.Project, World.Release, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Should_Answer401_When_CycleTimeCarriesNoToken()
    {
        var response = await Anonymous.CycleTimeRawAsync(World.Project, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Should_Answer401_When_TheFlowCarriesNoToken()
    {
        var response = await Anonymous.FlowRawAsync(World.Project, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
