using NSubstitute;
using Tcms.Execution.Ingestion;
using Tcms.Execution.Schedules;
using Tcms.Server.Seeding;

namespace Tcms.Server.UnitTests.Seeding;

[TestFixture]
public sealed class DemoAutomationSeederTests
{
    private ContentWorld world = null!;

    [SetUp]
    public void SetUp() => world = new ContentWorld();

    [TearDown]
    public async Task TearDown() => await world.DisposeAsync();

    [Test]
    public async Task Should_PostOneFailureAndOneSkipAmongTheKeys_When_Ingesting()
    {
        IngestionBody? sent = null;
        world.Ingestion.WhenForAnyArgs(service => service.IngestAsync(default, default, default, default, default))
            .Do(call => sent = call.Arg<IngestionBody>());

        await IngestAsync("a.one", "b.two", null, "c.three", " ", "d.four");

        Assert.Multiple(() =>
        {
            Assert.That(sent?.Report, Is.EqualTo(
                "<testsuite name=\"nightly\" tests=\"4\">\n"
                + "  <testcase name=\"a.one\" time=\"1.5\"/>\n"
                + "  <testcase name=\"b.two\" time=\"2.5\">\n    <failure message=\"expected 34.00 but was 38.99\"/>\n  </testcase>\n"
                + "  <testcase name=\"c.three\" time=\"3.5\">\n    <skipped/>\n  </testcase>\n"
                + "  <testcase name=\"d.four\" time=\"4.5\"/>\n"
                + "</testsuite>\n"));
            Assert.That(world.Report.Render(), Does.Contain("one CI-ingested run and its ingestion job"));
        });
    }

    [Test]
    public async Task Should_PostNothing_When_NoCaseHasAnAutomationKey()
    {
        await IngestAsync(null, "");

        await world.Ingestion.DidNotReceiveWithAnyArgs().IngestAsync(default, default, default, default, default);
    }

    [Test]
    public async Task Should_Refuse_When_TheReportWasAlreadyPosted()
    {
        world.Ingestion.IngestAsync(default, default, default, default, default)
            .ReturnsForAnyArgs(new IngestionWrite.Forbidden());

        await IngestAsync("a.one");

        Assert.That(world.Report.Render(), Does.Contain("ingestion was refused: Forbidden"));
    }

    [Test]
    public async Task Should_ScheduleTheFirstSuiteNightly_When_Scheduling()
    {
        RunScheduleBody? sent = null;
        world.Schedules.WhenForAnyArgs(service => service.CreateAsync(default, default, default!, default))
            .Do(call => sent = call.Arg<RunScheduleBody>());

        await ScheduleAsync(new OrderedDictionary<string, Guid> { ["Checkout"] = Ids.Of("Checkout"), ["Smoke"] = Ids.Of("Smoke") });

        Assert.Multiple(() =>
        {
            Assert.That(sent?.CronExpression, Is.EqualTo("0 30 2 * * *"));
            Assert.That(sent?.Scope?.SuiteIds, Is.EqualTo(new Guid?[] { Ids.Of("Checkout") }));
            Assert.That(world.Report.Render(), Does.Contain("a nightly run schedule"));
        });
    }

    [Test]
    public async Task Should_ReportNoSchedule_When_ThereIsNoSuiteOrItIsRefused()
    {
        await ScheduleAsync([]);
        world.Schedules.CreateAsync(default, default, default!, default).ReturnsForAnyArgs(new RunScheduleWrite.Forbidden());
        await ScheduleAsync(new OrderedDictionary<string, Guid> { ["Checkout"] = Ids.Of("Checkout") });

        Assert.That(world.Report.Render(), Does.Not.Contain("a nightly run schedule"));
        await world.Schedules.ReceivedWithAnyArgs(1).CreateAsync(default, default, default!, default);
    }

    private Task IngestAsync(params string?[] automationKeys) => world.Get<DemoAutomationSeeder>().IngestAsync(
        Fixed.Cast,
        Fixed.Project,
        Ids.Of("configuration"),
        [.. automationKeys.Select((key, index) => ContentWorld.Case($"case {index}", key))],
        world.Report,
        "label",
        CancellationToken.None);

    private Task ScheduleAsync(OrderedDictionary<string, Guid> suiteIds) => world.Get<DemoAutomationSeeder>().ScheduleAsync(
        Fixed.Cast, Fixed.Project, Ids.Of("configuration"), suiteIds, world.Report, "label", CancellationToken.None);
}
