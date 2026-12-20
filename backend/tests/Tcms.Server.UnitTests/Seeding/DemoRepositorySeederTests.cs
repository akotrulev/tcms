using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Repository.Cases;
using Tcms.Repository.Conditions;
using Tcms.Repository.Suites;
using Tcms.Server.Seeding;
using SuiteView = Tcms.Http.Contract.Suite;

namespace Tcms.Server.UnitTests.Seeding;

/// <summary>The settings, the feature tree, the conditions, the suites and the cases each depth asks for.</summary>
[TestFixture]
public sealed class DemoRepositorySeederTests
{
    private ContentWorld world = null!;
    private List<(Guid Author, CaseRequest Request, string? Key)> cases = null!;

    [SetUp]
    public void SetUp()
    {
        world = new ContentWorld();
        cases = [];
        world.Cases.WhenForAnyArgs(service => service.CreateAsync(default, default, default!, default, default))
            .Do(call => cases.Add((call.ArgAt<Guid>(0), call.ArgAt<CaseRequest>(2), call.ArgAt<string?>(3))));
    }

    [TearDown]
    public async Task TearDown() => await world.DisposeAsync();

    [TestCase("WEB", DemoSeedPlan.Depth.Full, true, 1)]
    [TestCase("MOB", DemoSeedPlan.Depth.Partial, false, 0)]
    public async Task Should_AskForThePolicyOfTheDepth_When_Seeding(string key, DemoSeedPlan.Depth depth, bool full, int peers)
    {
        await SeedAsync(key, depth);

        await world.Settings.Received(1).UpdateAsync(
            Fixed.Cast.AdminId,
            Fixed.Project,
            new ProjectSettingsBody(
                full, full, false, false, peers, false, full ? "REQUIRES_REREVIEW" : "ALLOWED", full, full, true),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_GoOnSeeding_When_TheSettingsAreRefused()
    {
        world.Settings.UpdateAsync(default, default, default, default).ReturnsForAnyArgs(new SettingsWrite.Forbidden());

        var repository = await SeedAsync("EHR", DemoSeedPlan.Depth.Partial);

        Assert.That(repository.Cases, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task Should_HangEachFeatureUnderItsParent_When_TheProjectIsFull()
    {
        var values = new List<ClassificationValueBody>();
        world.Values.WhenForAnyArgs(service => service.CreateAsync(default, default, default!, default))
            .Do(call => values.Add(call.Arg<ClassificationValueBody>()));

        await SeedAsync("WEB", DemoSeedPlan.Depth.Full);

        Assert.Multiple(() =>
        {
            Assert.That(values, Has.Count.EqualTo(8));
            Assert.That(values[1], Is.EqualTo(new ClassificationValueBody(Ids.Of("feature"), "Cart", Ids.Of("Storefront"), null)));
            Assert.That(values[^1], Is.EqualTo(new ClassificationValueBody(Ids.Of("feature"), "Fulfilment", null, null)));
            Assert.That(cases[0].Request.ClassificationValueIds, Is.EqualTo(new Guid?[] { Ids.Of("Storefront") }));
            Assert.That(cases[9].Request.ClassificationValueIds, Is.Empty, "the Gherkin case is unclassified");
        });
    }

    [Test]
    public async Task Should_LeaveCasesUnclassified_When_NoFeatureDimensionExists()
    {
        world.Classification.VocabularyAsync(default, default).ReturnsForAnyArgs([]);

        await SeedAsync("WEB", DemoSeedPlan.Depth.Full);

        Assert.That(cases.Select(made => made.Request.ClassificationValueIds), Has.All.Empty);
        await world.Values.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default);
    }

    [Test]
    public async Task Should_KeepOnlyTheFeaturesAccepted_When_SomeAreRefused()
    {
        world.Values.CreateAsync(default, default, default!, default).ReturnsForAnyArgs(new ClassificationWrite.Forbidden());

        await SeedAsync("WEB", DemoSeedPlan.Depth.Full);

        Assert.That(cases.Select(made => made.Request.ClassificationValueIds), Has.All.Empty);
    }

    [Test]
    public async Task Should_GiveTheFirstSuiteAndTheSecondCaseTheSharedCondition_When_TheProjectIsFull()
    {
        var suites = new List<SuiteBody>();
        world.Suites.WhenForAnyArgs(service => service.CreateAsync(default, default, default!, default, default))
            .Do(call => suites.Add(call.Arg<SuiteBody>()));

        await SeedAsync("WEB", DemoSeedPlan.Depth.Full);

        var shared = Ids.Of(DemoContent.SharedCardCondition);
        Assert.Multiple(() =>
        {
            Assert.That(suites.Select(suite => suite.Preconditions?.Count), Is.EqualTo(new int?[] { 1, 0, 0, 0 }));
            Assert.That(suites[0].Preconditions?[0]?.ConditionId, Is.EqualTo(shared));
            Assert.That(cases[1].Request.Preconditions?.Single()?.ConditionId, Is.EqualTo(shared));
            Assert.That(cases[0].Request.Preconditions, Is.Empty);
        });
    }

    [Test]
    public async Task Should_WriteNoConditions_When_EveryOneIsRefused()
    {
        world.Conditions.CreateAsync(default, default, default!, default).ReturnsForAnyArgs(new ConditionWrite.Forbidden());

        await SeedAsync("WEB", DemoSeedPlan.Depth.Full);

        Assert.That(cases.Select(made => made.Request.Preconditions), Has.All.Empty);
    }

    [Test]
    public async Task Should_AlternateTheAuthorsAndKeyEveryCase_When_Seeding()
    {
        await SeedAsync("MOB", DemoSeedPlan.Depth.Partial);

        Assert.Multiple(() =>
        {
            Assert.That(
                cases.Select(made => made.Author),
                Is.EqualTo(new[] { Fixed.Cast.Tester, Fixed.Cast.Engineer, Fixed.Cast.Engineer, Fixed.Cast.Tester }));
            Assert.That(cases[0].Key, Is.EqualTo($"demo-seed:{Fixed.Project}:case:{DemoContent.MobileCases[0].Title}"));
            Assert.That(cases[0].Request.EstimatedDurationSec, Is.EqualTo(120));
            Assert.That(cases[0].Request.SuiteId, Is.EqualTo(Ids.Of("Onboarding")));
            Assert.That(cases[0].Request.NotAutomatableReason, Is.Null);
        });
    }

    [Test]
    public async Task Should_SayWhyAndSplitTheKeywords_When_ACaseIsNotAutomatableOrGherkin()
    {
        await SeedAsync("WEB", DemoSeedPlan.Depth.Full);

        var gherkin = cases[^1].Request;
        Assert.Multiple(() =>
        {
            Assert.That(cases[7].Request.NotAutomatableReason, Does.Contain("30 real orders"));
            Assert.That(gherkin.StepFormat, Is.EqualTo(StepFormat.GHERKIN));
            Assert.That(gherkin.Steps?.Select(step => step?.Keyword), Is.EqualTo(new[] { "Given", "When", "Then", "When", "Then" }));
            Assert.That(gherkin.Steps?[0]?.Action, Is.EqualTo("the free-delivery threshold is 50.00"));
        });
    }

    [Test]
    public async Task Should_KeepTheReplayedRows_When_TheSeedHasRunBefore()
    {
        world.Suites.CreateAsync(default, default, default!, default, default)
            .ReturnsForAnyArgs(new SuiteWrite.Replayed(Views.Of<SuiteView>(new { id = Ids.Of("standing suite") })));
        world.Cases.CreateAsync(default, default, default!, default, default)
            .ReturnsForAnyArgs(new CaseWrite.Replayed(ContentWorld.Case("standing case")));

        var repository = await SeedAsync("EHR", DemoSeedPlan.Depth.Partial);

        Assert.Multiple(() =>
        {
            Assert.That(repository.SuiteIds.Values, Is.All.EqualTo(Ids.Of("standing suite")));
            Assert.That(repository.Cases.Select(view => view.Id), Is.All.EqualTo(Ids.Of("standing case")));
        });
    }

    [Test]
    public async Task Should_LeaveOutWhatWasRefused_When_SuitesAndCasesAreRefused()
    {
        world.Suites.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(new SuiteWrite.Forbidden());
        world.Cases.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(
            new CaseWrite.Invalid(new Dictionary<string, IReadOnlyList<string>> { ["title"] = ["Enter a title."] }),
            new CaseWrite.Forbidden());

        var repository = await SeedAsync("EHR", DemoSeedPlan.Depth.Partial);

        Assert.Multiple(() =>
        {
            Assert.That(repository.SuiteIds, Is.Empty);
            Assert.That(repository.Cases, Is.Empty);
        });
    }

    private Task<DemoRepository> SeedAsync(string key, DemoSeedPlan.Depth depth) => world.Get<DemoRepositorySeeder>().SeedAsync(
        Fixed.Cast, new DemoSeedPlan.ProjectSpec(key, key, "A project", depth, false), Fixed.Project, CancellationToken.None);
}
