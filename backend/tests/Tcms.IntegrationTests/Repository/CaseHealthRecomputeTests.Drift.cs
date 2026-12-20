namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// Automation drift, stale approval and condition drift: three derivations over three tables, each exercised on a case that satisfies one rung alone (§117's ladder
/// rule), because a fixture where one case satisfies two rungs passes against an implementation that computes only one. Every approved case here also raises
/// <c>incomplete</c> and every case <c>unlinked</c>, written out rather than filtered.
/// </summary>
public sealed partial class CaseHealthRecomputeTests
{
    [Test]
    public async Task Automation_Should_RaiseStaleAutomationAndLongUnexecuted_When_CiStoppedReportingForAnAutomatedCase()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("ciStopped"), Cancellation),
            Is.EquivalentTo(new[] { "stale_automation", "long_unexecuted", "unlinked" }),
            "nothing has run it in 120 days, so both are true and both are this job's");
    }

    [Test]
    public async Task Automation_Should_RaiseOnlyUnlinked_When_CiReportedInsideTheWindow()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(await health.SignalsAsync(world.Acme, world.Case("ciReporting"), Cancellation), Is.EqualTo(new[] { "unlinked" }));
    }

    [Test]
    public async Task Automation_Should_StayStale_When_APersonRanTheCaseByHandInsideTheWindow()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("ciStoppedRunByHand"), Cancellation),
            Is.EqualTo(new[] { "stale_automation", "unlinked" }),
            "the predicate is the newest INGESTED result, not the newest result: reading \"the last result\" for both signals reports this case healthy");
    }

    [Test]
    public async Task Automation_Should_NotRaiseStale_When_CiHasNeverReportedForAnAutomatedCase()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("ciNeverReported"), Cancellation),
            Is.EqualTo(new[] { "long_unexecuted", "unlinked" }),
            "\"stopped reporting\" presupposes started: no results at all is NEVER_EXECUTED's question, and only manual ones is nobody's yet");
    }

    [Test]
    public async Task Automation_Should_RaiseUndeclaredAutomation_When_AManualCaseTakesCiResults()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("undeclared"), Cancellation),
            Is.EqualTo(new[] { "unlinked", "undeclared_automation" }));
    }

    [Test]
    public async Task Automation_Should_RaiseUndeclaredAutomation_When_ANotAutomatableCaseTakesCiResults()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("undeclaredImpossible"), Cancellation),
            Is.EqualTo(new[] { "unlinked", "undeclared_automation" }),
            "wider than the MANUAL §6c names, and the loudest: this case is subtracted from the denominator of the coverage number the signal family keeps honest");
    }

    [Test]
    public async Task Automation_Should_ExpireUndeclaredAutomation_When_CiLastPostedOutsideTheWindow()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("undeclaredLapsed"), Cancellation),
            Is.EqualTo(new[] { "long_unexecuted", "unlinked" }),
            "unbounded, the signal could never go false: a claim with no route back");
    }

    [TestCase("never")]
    [TestCase("planned")]
    [TestCase("recent")]
    [TestCase("ancient")]
    [TestCase("revisited")]
    [TestCase("ciStopped")]
    [TestCase("ciReporting")]
    [TestCase("ciStoppedRunByHand")]
    [TestCase("ciNeverReported")]
    [TestCase("undeclared")]
    [TestCase("undeclaredLapsed")]
    [TestCase("undeclaredImpossible")]
    public async Task Automation_Should_NeverRaiseBothHalvesOfThePair_When_ACaseIsDerived(string marker)
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var raised = await health.SignalsAsync(world.Acme, world.Case(marker), Cancellation);

        Assert.That(
            raised.Count(signal => signal is "stale_automation" or "undeclared_automation"),
            Is.LessThan(2),
            $"case {marker} raised both halves of a pair that reads one fact on two sides of one cutoff: {string.Join(", ", raised)}");
    }

    [Test]
    public async Task Approval_Should_RaiseStaleApproval_When_TheCaseMovedPastTheVersionSomebodySignedOff()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("approvedThenEdited"), Cancellation),
            Is.EquivalentTo(new[] { "stale_approval", "never_executed", "unlinked", "incomplete" }));
    }

    [Test]
    public async Task Approval_Should_RaiseNothingOfItsOwn_When_TheCaseIsStillOnTheApprovedVersion()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("approvedAndUntouched"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked", "incomplete" }));
    }

    [Test]
    public async Task Approval_Should_NotBeStale_When_AnApprovedCaseHasNoSignOffRecordAtAll()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("approvedWithoutAReview"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked", "incomplete" }),
            "the opt-in is off by default and no review opens for a project that has not turned it on: this is where most approved cases are, and there is nothing to be stale");
    }

    [Test]
    public async Task Approval_Should_NotBeStale_When_TheCaseWasSentBackToDraftWithTheOldApprovalOnRecord()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("demotedAfterApproval"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "the review row stands as a record of something that happened, but the case no longer claims to be approved");
    }

    [Test]
    public async Task Approval_Should_NotBeStale_When_TheOldSignOffIsARejection()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("rejectedAtAnOldVersion"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked", "incomplete" }),
            "the predicate needs state APPROVED, not merely a review at an older version: a refusal to sign is not a sign-off that has aged");
    }

    [Test]
    public async Task Approval_Should_LetTheHighestApprovedVersionDecide_When_ACaseWasApprovedTwice()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("approvedTwice"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked", "incomplete" }),
            "approved at v1 and again at v3, sitting on v3: the newest sign-off covers it");
    }

    [Test]
    public async Task Approval_Should_ClearTheFlag_When_AnEarlierTickLeftItOnACaseThatIsNotStale()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        await health.SetSignalAsync(world.Acme, world.Case("approvedAndUntouched"), "stale_approval", true, Cancellation);

        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("approvedAndUntouched"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked", "incomplete" }),
            "the case's status is a term in the expression, not a filter in the WHERE: a filter would skip the row and leave the flag for ever");
    }

    [Test]
    public async Task Condition_Should_RaiseDrift_When_TheLibraryEntryWasEditedSinceTheSnapshot()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("conditionEdited"), Cancellation),
            Is.EquivalentTo(new[] { "condition_drift", "never_executed", "unlinked" }));
    }

    [Test]
    public async Task Condition_Should_RaiseNothingOfItsOwn_When_TheEntryStillSaysWhatTheSnapshotRecorded()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("conditionUnchanged"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }));
    }

    [Test]
    public async Task Condition_Should_RaiseDrift_When_TheEntryWasRenamedWithTheSameSteps()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("conditionRetitled"), Cancellation),
            Is.EquivalentTo(new[] { "condition_drift", "never_executed", "unlinked" }),
            "the title is on the screen the tester reads: a comparison over the body alone calls a rename clean");
    }

    [Test]
    public async Task Condition_Should_RaiseDrift_When_TheEntryIsSoftDeletedAndByteIdentical()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("conditionDeleted"), Cancellation),
            Is.EquivalentTo(new[] { "condition_drift", "never_executed", "unlinked" }),
            "title and body match the snapshot, deleted_at is the only difference: an inner join would drop the row before any comparison ran and report the loudest drift clean");
    }

    [Test]
    public async Task Condition_Should_RaiseDrift_When_OnlyThePostconditionArmDrifted()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("postconditionEdited"), Cancellation),
            Is.EquivalentTo(new[] { "condition_drift", "never_executed", "unlinked" }),
            "its preconditions are clean: an implementation that unnested one array passes every other test in this class");
    }

    [Test]
    public async Task Condition_Should_RaiseNothing_When_TheSnapshotHasNoConditions()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("caseWithoutConditions"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "bool_or over zero rows is NULL and condition_drift is NOT NULL: without the coalesce the recompute aborts and takes every other signal with it");
    }

    [Test]
    public async Task Condition_Should_RaiseNothing_When_TheCaseHasNoVersionToHaveDriftedFrom()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("caseWithoutAVersion"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "every case authored before the write path existed is in this state permanently: a comparison that was never taken cannot be reported as drift");
    }

    [Test]
    public async Task Condition_Should_LetTheNewestSnapshotDecide_When_AnOlderOneDrifted()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("driftInAnOldVersion"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "v1 recorded the old body and v2 the current one: folding over every version reports a case as drifted for ever the moment it was edited once");
    }

    [Test]
    public async Task Condition_Should_ClearTheFlag_When_TheLibraryWasRevertedAndAnEarlierTickLeftIt()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        await health.SetSignalAsync(world.Acme, world.Case("conditionUnchanged"), "condition_drift", true, Cancellation);

        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("conditionUnchanged"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "the comparison is content, so reverting the library reverts the signal: a timestamp spelling would outlive its cause");
    }
}
