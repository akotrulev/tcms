using Tcms.Execution.Ingestion;
using Tcms.Execution.UnitTests.Runs;
using Tcms.Http.Contract;

namespace Tcms.Execution.UnitTests.Ingestion;

[TestFixture]
public sealed class IngestionRulesTests
{
    private static CaseMatch Match(string name, IngestedOutcome outcome, int? caseNumber) =>
        new(
            new IngestedResult(null, name, outcome, null, null),
            caseNumber is null ? MatchKinds.Unmatched : MatchKinds.AutomationKey,
            caseNumber is { } number ? TestIds.Of(number) : null);

    [Test]
    public void Should_HoldTheWorstOutcomePerCaseInReportOrder_When_SeveralTestsMatchOne()
    {
        var byCase = IngestionRules.WorstPerCase(
        [
            Match("skipped", IngestedOutcome.SKIPPED, 2),
            Match("pass", IngestedOutcome.PASSED, 1),
            Match("error", IngestedOutcome.ERRORED, 1),
            Match("fail", IngestedOutcome.FAILED, 1),
            Match("second fail", IngestedOutcome.FAILED, 1),
            Match("nothing", IngestedOutcome.FAILED, null),
        ]);

        Assert.That(byCase.Select(match => match.Result.Name), Is.EqualTo(new[] { "skipped", "fail" }));
    }

    [Test]
    public void Should_ListWhatRecordedNothing_When_ACaseIsUnplacedOrNotInTheRun()
    {
        var unmatched = IngestionRules.UnmatchedIn(
            [Match("Landed", IngestedOutcome.PASSED, 1), Match("Not In Run", IngestedOutcome.FAILED, 2), Match("Ghost", IngestedOutcome.SKIPPED, null)],
            new HashSet<Guid> { TestIds.Of(1) });

        Assert.That(
            unmatched,
            Is.EqualTo(new[]
            {
                new UnmatchedTest("Not In Run", "not in run", IngestedOutcome.FAILED),
                new UnmatchedTest("Ghost", "ghost", IngestedOutcome.SKIPPED),
            }));
    }

    [Test]
    public void Should_NameTheMissingKindsInOrder_When_TheProjectCannotRecordThem()
    {
        var refusal = IngestionRules.MissingKinds(
            [
                Match("s", IngestedOutcome.SKIPPED, 1),
                Match("e", IngestedOutcome.ERRORED, 2),
                Match("f", IngestedOutcome.FAILED, 3),
                Match("unplaced", IngestedOutcome.PASSED, null),
            ],
            []);

        Assert.That(
            refusal,
            Is.EqualTo("This project has no result status of kind FAILED, SKIPPED, so those results have nowhere to go. "
                + "Add one in the project's result statuses."));
    }

    [Test]
    public void Should_RefuseNothing_When_TheMatchedKindsAreHeld() =>
        Assert.That(
            IngestionRules.MissingKinds(
                [Match("p", IngestedOutcome.PASSED, 1), Match("unplaced", IngestedOutcome.SKIPPED, null)], [StatusKind.PASSED]),
            Is.Null);

    [TestCase("Nightly", "4412", "Nightly")]
    [TestCase(" ", "4412", "CI 4412")]
    [TestCase(null, " ", "Ingested results")]
    public void Should_NameTheRunAfterTheBuild_When_TheJobSendsNoName(string? runName, string? build, string expected) =>
        Assert.That(IngestionRules.RunName(runName, build), Is.EqualTo(expected));

    [Test]
    public void Should_PrefixTheRunKey_When_ItIsDerived() =>
        Assert.That(IngestionRules.RunKey("build-7"), Is.EqualTo("ingest:build-7"));

    [TestCase(IngestedOutcome.PASSED, StatusKind.PASSED)]
    [TestCase(IngestedOutcome.FAILED, StatusKind.FAILED)]
    [TestCase(IngestedOutcome.ERRORED, StatusKind.FAILED)]
    [TestCase(IngestedOutcome.SKIPPED, StatusKind.SKIPPED)]
    public void Should_RecordAsAKind_When_AnOutcomeIsMapped(IngestedOutcome outcome, StatusKind expected) =>
        Assert.That(outcome.Kind(), Is.EqualTo(expected));
}
