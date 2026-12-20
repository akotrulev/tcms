using NSubstitute;
using Tcms.Execution.Runs;
using Tcms.Repository.Health;
using Tcms.Server.Seeding;

namespace Tcms.Server.UnitTests.Seeding;

/// <summary>Which runs each depth gets, and that the read models are refreshed after them.</summary>
[TestFixture]
public sealed class DemoExecutionSeederTests
{
    private ContentWorld world = null!;
    private List<RunWriteBody> runs = null!;

    [SetUp]
    public void SetUp()
    {
        world = new ContentWorld();
        runs = [];
        world.Runs.WhenForAnyArgs(service => service.CreateAsync(default, default, default!, default, default))
            .Do(call => runs.Add(call.Arg<RunWriteBody>()));
    }

    [TearDown]
    public async Task TearDown() => await world.DisposeAsync();

    [Test]
    public async Task Should_SeedThreeRunsAnIngestionAndASchedule_When_TheProjectIsFull()
    {
        await SeedAsync("WEB", DemoSeedPlan.Depth.Full);

        Assert.Multiple(() =>
        {
            Assert.That(runs.Select(run => run.Name), Is.EqualTo(new[]
            {
                "Regression — 2026.8.0 release candidate", "Smoke — nightly", "Accessibility sweep — not started",
            }));
            Assert.That(runs.Select(run => run.BuildNumber), Is.EqualTo(new[] { "1841", "1842", "1843" }));
            Assert.That(world.Report.Render(), Does.Contain("WEB — run closed with 4 results").And.Contain("WEB — one run in progress"));
        });
        await world.Ingestion.ReceivedWithAnyArgs(1).IngestAsync(default, default, default, default, default);
        await world.Schedules.ReceivedWithAnyArgs(1).CreateAsync(default, default, default!, default);
    }

    [TestCase("MOB", "5.2.0")]
    [TestCase("EHR", "3.1.4")]
    public async Task Should_CloseOneRunAndRefreshTheReadModels_When_TheProjectIsPartial(string key, string release)
    {
        await SeedAsync(key, DemoSeedPlan.Depth.Partial);

        Assert.That(runs.Single().ReleaseVersion, Is.EqualTo(release));
        await world.RunStatuses.Received(1).SetStatusAsync(
            Fixed.Cast.Lead, Fixed.Project, Arg.Any<Guid>(), new RunStatusBody("COMPLETED"), Arg.Any<CancellationToken>());
        await world.Ingestion.DidNotReceiveWithAnyArgs().IngestAsync(default, default, default, default, default);
        Received.InOrder(() =>
        {
            _ = world.Rollups.RefreshAsync(Arg.Any<CancellationToken>());
            _ = world.Facts.RefreshAsync(Arg.Any<CancellationToken>());
            _ = world.Health.RecomputeAsync(HealthTrigger.Schedule, Arg.Any<CancellationToken>());
        });
    }

    [Test]
    public async Task Should_NeitherCloseNorRecord_When_EveryRunIsRefused()
    {
        world.Runs.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(new RunWrite.Forbidden());

        await SeedAsync("WEB", DemoSeedPlan.Depth.Full);

        await world.RunStatuses.DidNotReceiveWithAnyArgs().SetStatusAsync(default, default, default, default!, default);
        await world.Executions.DidNotReceiveWithAnyArgs()
            .RecordAsync(default, default, default, default, default!, default, default);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Should_NoteAndSeedNoRun_When_ThereIsNoDefaultConfiguration(bool hidden)
    {
        world.Configurations.ListAsync(default, default, default).ReturnsForAnyArgs(hidden ? null : []);

        await SeedAsync("WEB", DemoSeedPlan.Depth.Full);

        Assert.That(world.Report.Render(), Does.Contain("WEB has no default configuration, so no run was seeded."));
        Assert.That(runs, Is.Empty);
    }

    [Test]
    public async Task Should_DoNothing_When_NoCaseWasMade()
    {
        await SeedAsync("WEB", DemoSeedPlan.Depth.Full, cases: 0);

        await world.Plans.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default, default);
        await world.Rollups.DidNotReceiveWithAnyArgs().RefreshAsync(default);
    }

    private Task SeedAsync(string key, DemoSeedPlan.Depth depth, int cases = 3) => world.Get<DemoExecutionSeeder>().SeedAsync(
        Fixed.Cast,
        new DemoSeedPlan.ProjectSpec(key, key, "A project", depth, false),
        Fixed.Project,
        new DemoRepository(
            new OrderedDictionary<string, Guid> { ["Checkout"] = Ids.Of("Checkout") },
            [.. Enumerable.Range(0, cases).Select(index => ContentWorld.Case($"case {index}", $"key.{index}"))]),
        world.Report,
        "label",
        CancellationToken.None);
}
