using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// The completeness check, then what the job must not touch, then the stamp. An approved case missing steps, an expected result or a classification is incomplete; a draft
/// or a deprecated one is not — the lifecycle gate is the signal. The boundaries are the shared row (each statement owns its columns and no other), the company wall and
/// idempotence; the stamp is what makes an empty "Needs attention" panel honest.
/// </summary>
public sealed partial class CaseHealthRecomputeTests
{
    [Test]
    public async Task Complete_Should_RaiseNothingOfItsOwn_When_AnApprovedCaseHasStepsAnExpectedResultAndAClassification()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(await health.SignalsAsync(world.Acme, world.Case("complete"), Cancellation), Is.EqualTo(new[] { "never_executed", "unlinked" }));
    }

    [Test]
    public async Task Complete_Should_RaiseIncomplete_When_AnApprovedCaseHasNoStepsAtAll()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("approvedWithoutSteps"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked", "incomplete" }),
            "it states its outcome and is classified; the instructions are what is missing, and a signed-off case nobody can follow is the loudest of the three terms");
    }

    [Test]
    public async Task Complete_Should_RaiseIncomplete_When_NothingAnywhereSaysWhatShouldHappen()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("approvedWithoutAnExpectedResult"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked", "incomplete" }));
    }

    [Test]
    public async Task Complete_Should_AcceptACaseLevelOutcome_When_TheStepsStateNoneOfTheirOwn()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("approvedWithACaseLevelOutcome"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "the two spellings are alternatives, not a checklist: requiring both fires on almost every case in the product");
    }

    [Test]
    public async Task Complete_Should_RaiseIncomplete_When_TheExpectedResultsAreMadeOfSpaces()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("approvedWithABlankExpectedResult"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked", "incomplete" }),
            "btrim rather than IS NOT NULL: a present, empty string is what a rich-text editor leaves when somebody clears a field");
    }

    [Test]
    public async Task Complete_Should_RaiseIncomplete_When_AnApprovedCaseIsUnclassified()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("approvedWithoutAClassification"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked", "incomplete" }),
            "any row is the whole predicate: no dimension is required, so there is no per-project spelling of \"its classification\" to read");
    }

    [Test]
    public async Task Complete_Should_NotRaiseIncomplete_When_TheCaseIsADraftMissingEverything()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("draftMissingEverything"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "dropping the lifecycle term fires the signal on every case somebody is writing, and reports ordinary work in progress as a fault");
    }

    [Test]
    public async Task Complete_Should_NotRaiseIncomplete_When_TheCaseIsDeprecatedAndMissingEverything()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("deprecatedMissingEverything"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "\"approved but missing…\" is one status, not \"anything past draft\": a retired case is not going to be finished");
    }

    [Test]
    public async Task Complete_Should_AcceptAThenRow_When_AGherkinCaseHasOneAndNoOtherExpectedResult()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("anApprovedGherkinCase"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "a THEN clause is an expected result; the case has no gherkin_source at all, so a predicate reading the blob and one dropping the THEN term both call it incomplete");
    }

    [Test]
    public async Task Complete_Should_RaiseIncomplete_When_AGherkinCaseHasOnlyGivenAndWhenRows()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("aGherkinCaseThatAssertsNothing"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked", "incomplete" }),
            "the bound on the arm above: without it \"any Gherkin case with rows\" would pass and the THEN term would be decoration");
    }

    [Test]
    public async Task Complete_Should_RaiseIncomplete_When_AScenarioIsStillInTheBlobWithNoRows()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("anUnmigratedScenario"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked", "incomplete" }),
            "the blob is not a procedure a tester can be handed a step at a time, so saying so is what makes migrate-gherkin-source findable");
    }

    [Test]
    public async Task Complete_Should_RaiseIncomplete_When_TheScenarioIsEmptyAndHasNoRows()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("anApprovedEmptyScenario"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked", "incomplete" }));
    }

    [Test]
    public async Task Complete_Should_ClearTheFlag_When_AnEarlierTickLeftItOnAFinishedCase()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        await health.SetSignalAsync(world.Acme, world.Case("complete"), "incomplete", true, Cancellation);

        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("complete"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "a false is written rather than merely not written: this is the signal whose cause a person clears deliberately, by finishing the case");
    }

    [TestCaseSource(typeof(CaseHealthStatementRows), nameof(CaseHealthStatementRows.All))]
    public async Task Boundary_Should_WriteOnlyItsOwnColumns_When_OneStatementRunsOnASharedRow(CaseHealthStatement statement)
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        var recent = world.Case("recent");
        await health.SetEverySignalAsync(world.Acme, recent, Cancellation);

        await flow.RunAsync(world.Acme, statement, Cancellation);

        var expected = CaseHealthProbe.SignalColumns.Except(statement.Owns).Union(["unlinked"]).ToList();
        Assert.That(
            await health.SignalsAsync(world.Acme, recent, Cancellation),
            Is.EquivalentTo(expected),
            $"{statement.Name} must recompute {string.Join(", ", statement.Owns)} and leave every other column on the shared row as it found it; the case raises only unlinked, so "
            + "the surviving set is everything the statement does not own, plus unlinked, which is true either way");
    }

    [Test]
    public async Task Boundary_Should_WriteNothingInAnotherCompany_When_OneCompanyIsRecomputed()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        var beforeItsOwn = await health.HasRowAsync(world.Umbra, world.Case("foreign"), Cancellation);

        await flow.RecomputeAsync(world.Umbra, Cancellation);

        Assert.That(beforeItsOwn, Is.False, "Umbra's case must be invisible to a recompute run in Acme's context: the statements carry no company predicate and rely on row-level security for the read and the write");
        Assert.That(await health.HasRowAsync(world.Umbra, world.Case("foreign"), Cancellation), Is.True, "and reachable from its own");
    }

    [Test]
    public async Task Boundary_Should_ChangeNothing_When_TheRecomputeRunsASecondTime()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        var first = await health.SignalsAsync(world.Acme, world.Case("ancient"), Cancellation);

        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(await health.SignalsAsync(world.Acme, world.Case("ancient"), Cancellation), Is.EqualTo(first), "the job reruns hourly for ever; drift here compounds silently");
    }

    [Test]
    public async Task Stamp_Should_CarryWhenTheRowWasDerived_When_TheCompanyWasRecomputed()
    {
        var before = world.Now - TimeSpan.FromSeconds(5);

        await flow.RecomputeAsync(world.Acme, Cancellation);

        var computedAt = await health.ComputedAtAsync(world.Acme, world.Case("recent"), Cancellation);
        Assert.That(computedAt, Is.GreaterThan(before), "a row derived just now must carry when: the dashboard stops saying \"nobody has looked\"");
    }

    [Test]
    public async Task Stamp_Should_GiveACleanCaseARow_When_TheCompanyWasRecomputed()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.HasRowAsync(world.Acme, world.Case("recent"), Cancellation),
            Is.True,
            "a case with no signals and no row is indistinguishable from one nobody has computed, which is the distinction computed_at exists to draw");
    }
}
