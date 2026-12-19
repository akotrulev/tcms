using NSubstitute;
using Tcms.Server.Seeding;

namespace Tcms.Server.UnitTests.Seeding;

/// <summary>Which projects are filled, and in what order.</summary>
[TestFixture]
public sealed class DemoProjectSeederTests
{
    private ContentWorld world = null!;

    [SetUp]
    public void SetUp() => world = new ContentWorld();

    [TearDown]
    public async Task TearDown() => await world.DisposeAsync();

    [Test]
    public async Task Should_SayItWasLeftEmpty_When_TheProjectIsEmpty()
    {
        await SeedAsync(Spec("PAY", DemoSeedPlan.Depth.Empty), force: true);

        Assert.That(world.Report.Render(), Does.Contain("PAY left empty, so the empty states are reachable"));
        await world.Settings.DidNotReceiveWithAnyArgs().UpdateAsync(default, default, default, default);
    }

    [Test]
    public async Task Should_LeaveTheProjectAloneWithANote_When_ItHoldsCasesAndTheRunIsNotForced()
    {
        world.Store.HasLiveCasesAsync(Fixed.Project, Arg.Any<CancellationToken>()).Returns(true);

        await SeedAsync(Spec("WEB", DemoSeedPlan.Depth.Full), force: false);

        Assert.Multiple(() =>
        {
            Assert.That(world.Report.IsComplete, Is.True);
            Assert.That(world.Report.Render(), Does.Contain("WEB already holds cases and was left alone. --force adds more."));
        });
        await world.Cases.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default, default);
    }

    [Test]
    public async Task Should_SeedTheRepositoryThenTheRunsThenTheWorkspace_When_AForcedProjectHoldsCases()
    {
        world.Store.HasLiveCasesAsync(Fixed.Project, Arg.Any<CancellationToken>()).Returns(true);

        await SeedAsync(Spec("WEB", DemoSeedPlan.Depth.Full), force: true);

        var lines = world.Report.Render();
        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain("WEB — 4 suites, 10 cases"));
            Assert.That(lines.IndexOf("10 cases", StringComparison.Ordinal),
                Is.LessThan(lines.IndexOf("run closed with", StringComparison.Ordinal)));
            Assert.That(lines, Does.Contain("Doc page 'Test approach' was refused"), "the workspace ran over the same project");
        });
    }

    private static DemoSeedPlan.ProjectSpec Spec(string key, DemoSeedPlan.Depth depth) => new(key, key, "A project", depth, false);

    private Task SeedAsync(DemoSeedPlan.ProjectSpec spec, bool force) => world.Get<DemoProjectSeeder>().SeedAsync(
        Fixed.Cast, spec, Fixed.Project, force, world.Report, "label", CancellationToken.None);
}
