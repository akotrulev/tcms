using NSubstitute;
using Tcms.Execution.Plans;
using Tcms.Http.Contract;
using Tcms.Server.Seeding;

namespace Tcms.Server.UnitTests.Seeding;

[TestFixture]
public sealed class DemoPlanSeederTests
{
    private ContentWorld world = null!;

    [SetUp]
    public void SetUp() => world = new ContentWorld();

    [TearDown]
    public async Task TearDown() => await world.DisposeAsync();

    [Test]
    public async Task Should_PlanThreeWeeksOutWithOneSectionPerSuite_When_Creating()
    {
        PlanWriteBody? sent = null;
        world.Plans.WhenForAnyArgs(service => service.CreateAsync(default, default, default!, default, default))
            .Do(call => sent = call.Arg<PlanWriteBody>());

        await SeedAsync(DemoSeedPlan.Depth.Partial);

        Assert.Multiple(() =>
        {
            Assert.That(sent?.Name, Is.EqualTo("5.2.0 release test plan"));
            Assert.That(sent?.MilestoneDate, Is.EqualTo(new DateOnly(2027, 1, 5)));
            Assert.That(sent?.Sections?.Select(section => section?.Name), Is.EqualTo(new[] { "Onboarding", "Offline" }));
            Assert.That(sent?.ExitCriteria, Has.Count.EqualTo(2));
        });
        await world.PlanStatuses.DidNotReceiveWithAnyArgs().SetStatusAsync(default, default, default, default!, default);
    }

    [Test]
    public async Task Should_ApproveThePlan_When_TheProjectIsFull()
    {
        var planId = await SeedAsync(DemoSeedPlan.Depth.Full);

        Assert.That(planId, Is.EqualTo(Ids.Of("plan")));
        await world.PlanStatuses.Received(1).SetStatusAsync(
            Fixed.Cast.Lead, Fixed.Project, Ids.Of("plan"), new PlanStatusBody("APPROVED"), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_TakeTheStandingPlan_When_Replayed()
    {
        world.Plans.CreateAsync(default, default, default!, default, default)
            .ReturnsForAnyArgs(new PlanWrite.Replayed(Views.Of<TestPlan>(new { id = Ids.Of("standing") })));

        var planId = await SeedAsync(DemoSeedPlan.Depth.Partial);

        Assert.That(planId, Is.EqualTo(Ids.Of("standing")));
    }

    [TestCase(true, "Plan for 5.2.0 was refused: Invalid {name=[Enter a name.]}")]
    [TestCase(false, "Plan for 5.2.0 was refused: Forbidden")]
    public async Task Should_RefuseAndAnswerNoPlan_When_TheCreateIsRefused(bool invalid, string refusal)
    {
        world.Plans.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(invalid
            ? new PlanWrite.Invalid(new Dictionary<string, IReadOnlyList<string>> { ["name"] = ["Enter a name."] })
            : new PlanWrite.Forbidden());

        var planId = await SeedAsync(DemoSeedPlan.Depth.Full);

        Assert.Multiple(() =>
        {
            Assert.That(planId, Is.Null);
            Assert.That(world.Report.Render(), Does.Contain(refusal));
        });
        await world.PlanStatuses.DidNotReceiveWithAnyArgs().SetStatusAsync(default, default, default, default!, default);
    }

    private Task<Guid?> SeedAsync(DemoSeedPlan.Depth depth) => world.Get<DemoPlanSeeder>().SeedAsync(
        Fixed.Cast,
        new DemoSeedPlan.ProjectSpec("MOB", "Apps", "A project", depth, false),
        Fixed.Project,
        "5.2.0",
        new OrderedDictionary<string, Guid> { ["Onboarding"] = Ids.Of("Onboarding"), ["Offline"] = Ids.Of("Offline") },
        world.Report,
        CancellationToken.None);
}
