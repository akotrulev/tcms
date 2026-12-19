using NSubstitute;
using Tcms.Execution.Attachments;
using Tcms.Execution.Defects;
using Tcms.Execution.Executions;
using Tcms.Execution.Runs;
using Tcms.Http.Contract;
using Tcms.Server.Seeding;

namespace Tcms.Server.UnitTests.Seeding;

[TestFixture]
public sealed class DemoRunSeederTests
{
    private static readonly Guid Run = Ids.Of("run");

    private ContentWorld world = null!;
    private List<(Guid Tester, ExecutionResultBody Body)> results = null!;

    [SetUp]
    public void SetUp()
    {
        world = new ContentWorld();
        results = [];
        world.Executions
            .WhenForAnyArgs(service => service.RecordAsync(default, default, default, default, default!, default, default))
            .Do(call => results.Add((call.ArgAt<Guid>(0), call.Arg<ExecutionResultBody>())));
    }

    [TearDown]
    public async Task TearDown() => await world.DisposeAsync();

    [Test]
    public async Task Should_SpreadTheVerdictsAndAlternateTheTesters_When_Recording()
    {
        var recorded = await RecordAsync(withEvidence: false, everything: true);

        Assert.Multiple(() =>
        {
            Assert.That(recorded, Is.EqualTo(4));
            Assert.That(
                results.Select(result => result.Body.StatusId),
                Is.EqualTo(new Guid?[] { Ids.Of("Passed"), Ids.Of("Passed"), Ids.Of("Failed"), Ids.Of("Passed") }));
            Assert.That(
                results.Select(result => result.Tester),
                Is.EqualTo(new[] { Fixed.Cast.Engineer, Fixed.Cast.Tester, Fixed.Cast.Engineer, Fixed.Cast.Tester }));
            Assert.That(results[1].Body.DurationMs, Is.EqualTo(129_000));
            Assert.That(results[2].Body.Comment, Does.Contain("NW-2214"));
            Assert.That(results[0].Body.Comment, Is.Null);
        });
        await world.Evidence.DidNotReceiveWithAnyArgs().AttachAsync(default, default, default, default, default!, default);
    }

    [Test]
    public async Task Should_FailOnlyTheLastStep_When_TheExecutionFails()
    {
        await RecordAsync(withEvidence: false, everything: true);

        var failed = results[2].Body.StepResults;
        Assert.Multiple(() =>
        {
            Assert.That(failed?.Select(step => step?.StatusId), Is.EqualTo(new Guid?[] { Ids.Of("Passed"), Ids.Of("Failed") }));
            Assert.That(failed?[1]?.Comment, Is.EqualTo("This is the step it goes wrong on."));
            Assert.That(results[0].Body.StepResults?.Select(step => step?.Comment), Has.All.Null);
        });
    }

    [Test]
    public async Task Should_AttachTheFileAndLinkTheDefect_When_AFailureCarriesEvidence()
    {
        await RecordAsync(withEvidence: true, everything: false);

        Assert.That(results, Has.Count.EqualTo(3));
        await world.Evidence.Received(1).AttachAsync(
            Fixed.Cast.Engineer, Fixed.Project, Run, Ids.Of("three"),
            Arg.Is<EvidenceUpload>(upload => upload.File.Filename == "failure-notes.txt"), Arg.Any<CancellationToken>());
        await world.Defects.Received(1).LinkAsync(
            Fixed.Cast.Engineer, Fixed.Project, Run, Ids.Of("three"),
            new DefectLinkBody(null, "NW-2214", "https://issues.northwind.test/browse/NW-2214"), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_RefuseEachResultAndCountNone_When_TheRunIsClosed()
    {
        world.Executions.RecordAsync(default, default, default, default, default!, default, default)
            .ReturnsForAnyArgs(new ExecutionWrite.RunClosed());

        var recorded = await RecordAsync(withEvidence: true, everything: true);

        Assert.Multiple(() =>
        {
            Assert.That(recorded, Is.Zero);
            Assert.That(world.Report.Render(), Does.Contain($"Result for execution {Ids.Of("one")} was refused: RunClosed"));
        });
        await world.Evidence.DidNotReceiveWithAnyArgs().AttachAsync(default, default, default, default, default!, default);
    }

    [Test]
    public async Task Should_SendNoSteps_When_TheExecutionCannotBeRead()
    {
        world.Executions.FindAsync(default, default, default, default, default).ReturnsForAnyArgs((TestExecution?)null);

        await RecordAsync(withEvidence: false, everything: false);

        Assert.That(results.Select(result => result.Body.StepResults), Has.All.Empty);
    }

    [Test]
    public async Task Should_RecordNothing_When_TheStatusesOrTheRunAreMissing()
    {
        var withoutStatuses = await world.Get<DemoRunSeeder>().RecordVerdictsAsync(
            Fixed.Cast, Fixed.Project, Run, new Dictionary<string, Guid>(), true, true, world.Report, CancellationToken.None);
        world.RunReads.FindOneAsync(default, default, default, default).ReturnsForAnyArgs((TestRunDetail?)null);
        var withoutARun = await RecordAsync(withEvidence: true, everything: true);

        Assert.That(withoutStatuses + withoutARun, Is.Zero);
        Assert.That(results, Is.Empty);
    }

    [Test]
    public async Task Should_AnswerTheStandingRun_When_Replayed()
    {
        world.Runs.CreateAsync(default, default, default!, default, default)
            .ReturnsForAnyArgs(new RunWrite.Replayed(Views.Of<TestRun>(new { id = Ids.Of("standing") })));

        Assert.That(await CreateAsync(), Is.EqualTo(Ids.Of("standing")));
    }

    [Test]
    public async Task Should_RefuseAndAnswerNoRun_When_TheCreateIsGated()
    {
        world.Runs.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(new RunWrite.Gated("drafts"));

        var runId = await CreateAsync();

        Assert.Multiple(() =>
        {
            Assert.That(runId, Is.Null);
            Assert.That(world.Report.Render(), Does.Contain("Run 'Smoke — nightly' was refused: Gated"));
        });
    }

    private Task<Guid?> CreateAsync() => world.Get<DemoRunSeeder>().CreateAsync(
        Fixed.Cast, Fixed.Project, Ids.Of("plan"), Ids.Of("configuration"), [Ids.Of("a")], "Smoke — nightly", "2026.8.0", "1842",
        world.Report, CancellationToken.None);

    private Task<int> RecordAsync(bool withEvidence, bool everything) => world.Get<DemoRunSeeder>().RecordVerdictsAsync(
        Fixed.Cast,
        Fixed.Project,
        Run,
        new[] { "Passed", "Failed", "Blocked", "Skipped" }.ToDictionary(name => name, Ids.Of),
        withEvidence,
        everything,
        world.Report,
        CancellationToken.None);
}
