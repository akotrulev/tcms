using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Runs;

namespace Tcms.Tracker.UnitTests.Releases.Runs;

/// <summary>Plan 045: the shape of a finish and of a confirmation.</summary>
[TestFixture]
public sealed class RunFinishRulesTests
{
    private static RunFinishBody Finish(
        IReadOnlyList<RunFinishIssueBody?>? issues = null,
        IReadOnlyList<RunFinishAssumptionBody?>? assumptions = null,
        IReadOnlyList<RunDeviationBody?>? deviations = null,
        string? leftBehind = null) =>
        new(issues, assumptions, deviations, leftBehind);

    private static IEnumerable<string> Refused(RunFinishBody? body) =>
        RunRules.TryReadFinish(body, out _, out var refused) ? [] : refused.Keys;

    private static RunFinishContent Accepted(RunFinishBody body)
    {
        Assert.That(RunRules.TryReadFinish(body, out var content, out _), Is.True);
        return content!;
    }

    private static RunFinishAssumptionBody Assumption(
        string? question = "Which browser?", string? assumed = "Chrome", string? issueKey = null, string? answer = null) =>
        new(issueKey, question, assumed, answer);

    [Test]
    public void Should_AcceptNothingSaid_When_TheResultsSayItAll()
    {
        var content = Accepted(Finish());

        Assert.Multiple(() =>
        {
            Assert.That(content.Issues, Is.Empty);
            Assert.That(content.Assumptions, Is.Empty);
            Assert.That(content.Deviations, Is.Empty);
            Assert.That(content.LeftBehind, Is.Null);
        });
    }

    [Test]
    public void Should_TrimTextsAndDropBlankOnes_When_TheFinishIsRead()
    {
        var content = Accepted(Finish(
            issues: [new(" PAY-1 ", RunIssueResult.NOT_TESTED, "  ")],
            assumptions: [Assumption(" Which? ", " Chrome ", " ", " ")],
            deviations: [new(" T4 not run ", " no card ")],
            leftBehind: " two refunds "));

        Assert.Multiple(() =>
        {
            Assert.That((content.Issues[0].Key, content.Issues[0].Value.Note), Is.EqualTo(("PAY-1", (string?)null)));
            Assert.That(content.Assumptions[0], Is.EqualTo(new AssumptionContent(null, "Which?", "Chrome", null)));
            Assert.That(content.Deviations[0], Is.EqualTo(new RunDeviation("T4 not run", "no card")));
            Assert.That(content.LeftBehind, Is.EqualTo("two refunds"));
        });
    }

    [Test]
    public void Should_RefuseTheBody_When_NoneWasSent() => Assert.That(Refused(null), Is.EqualTo(new[] { "body" }));

    [Test]
    public void Should_NameEachMemberAtFault_When_AnIssueIsUnnamedRepeatedOrSaysTooMuch() =>
        Assert.That(
            Refused(Finish(issues:
            [
                null, new("PAY-1", null, null), new("PAY-1", null, new string('n', 4001)),
            ])),
            Is.EqualTo(new[] { "issues[0].key", "issues[2].key", "issues[2].note" }));

    [Test]
    public void Should_NameEachMemberAtFault_When_AnAssumptionOrADeviationIsIncomplete() =>
        Assert.That(
            Refused(Finish(
                assumptions: [Assumption(null, new string('a', 501))],
                deviations: [new(" ", null)],
                leftBehind: new string('l', 4001))),
            Is.EqualTo(new[]
            {
                "assumptions[0].question", "assumptions[0].assumed", "deviations[0].what", "deviations[0].why",
                "leftBehind",
            }));

    [Test]
    public void Should_RefuseTheLists_When_TheyHoldMoreThanFifty() =>
        Assert.That(
            Refused(Finish(
                assumptions: [.. Enumerable.Repeat(Assumption(), 51)],
                deviations: [.. Enumerable.Repeat(new RunDeviationBody("a", "b"), 51)])),
            Is.EqualTo(new[] { "assumptions", "deviations" }));

    [TestCase(null, null)]
    [TestCase("   ", null)]
    [TestCase(" Firefox. ", "Firefox.")]
    public void Should_ReadTheCorrection_When_AnAssumptionIsConfirmed(string? sent, string? stored)
    {
        var accepted = RunRules.TryReadCorrection(new RunAssumptionBody(sent), out var correction, out _);

        Assert.That((accepted, correction), Is.EqualTo((true, stored)));
    }

    [Test]
    public void Should_RefuseTheCorrection_When_ItIsTooLong()
    {
        RunRules.TryReadCorrection(new RunAssumptionBody(new string('c', 501)), out _, out var refused);

        Assert.That(refused?.Keys, Is.EqualTo(new[] { "correction" }));
    }

    [Test]
    public void Should_RefuseTheConfirmation_When_NoBodyWasSent()
    {
        RunRules.TryReadCorrection(null, out _, out var refused);

        Assert.That(refused?.Keys, Is.EqualTo(new[] { "body" }));
    }
}
