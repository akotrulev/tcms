using Microsoft.AspNetCore.Http;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Packs;

namespace Tcms.Tracker.UnitTests.Releases.Packs;

/// <summary>What the sheet's routes answer to each outcome, with the codes of plan 044 §2.</summary>
[TestFixture]
public sealed class PackAnswerTests
{
    private static TrackerGate<PackOutcome> Allowed(PackOutcome outcome) => new TrackerGate<PackOutcome>.Allowed(outcome);

    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return Refusal(new PackOutcome.Invalid(new Dictionary<string, IReadOnlyList<string>>()), 400, "about:blank");
        yield return Refusal(new PackOutcome.PersonRequired(), 403, "person-required");
        yield return Refusal(new PackOutcome.NotCut(), 422, "release-not-cut");
        yield return Refusal(new PackOutcome.Frozen("Release 2.4.0 is closed."), 422, "release-frozen");
        yield return Refusal(new PackOutcome.NotAReleaseIssue(), 422, "not-a-release-issue");
        yield return Refusal(new PackOutcome.EntryHeld(), 409, "entry-held");
        yield return Refusal(new PackOutcome.EntryChanged(), 409, "entry-changed");
    }

    private static TestCaseData Refusal(PackOutcome outcome, int status, string type) =>
        new TestCaseData(outcome, status, type).SetArgDisplayNames(outcome.Name);

    [TestCaseSource(nameof(Refusals))]
    public void Should_AnswerTheProblem_When_TheSheetIsRefused(object outcome, int status, string type)
    {
        var problem = (ProblemResult)PackEndpoints.Answer(Allowed((PackOutcome)outcome));

        Assert.That((problem.Problem.Status, problem.Problem.Type), Is.EqualTo((status, type)));
    }

    [Test]
    public void Should_Answer200_When_SomethingWasReadOrSaved() =>
        Assert.Multiple(() =>
        {
            Assert.That(StatusOf(PackEndpoints.Answer(Allowed(new PackOutcome.Read(PackViews.Pack())))), Is.EqualTo(200));
            Assert.That(StatusOf(PackEndpoints.Answer(Allowed(new PackOutcome.Material(new PackMaterial([], null))))), Is.EqualTo(200));
            Assert.That(StatusOf(PackEndpoints.Answer(Allowed(new PackOutcome.Saved(PackViews.Issue(null))))), Is.EqualTo(200));
            Assert.That(StatusOf(PackEndpoints.Answer(Allowed(new PackOutcome.Prompt(new PackPrompt("# Test"))))), Is.EqualTo(200));
        });

    [Test]
    public void Should_Answer404_When_ThereIsNothingToShow() =>
        Assert.Multiple(() =>
        {
            Assert.That(StatusOf(PackEndpoints.Answer(Allowed(new PackOutcome.NotFound()))), Is.EqualTo(404));
            Assert.That(StatusOf(PackEndpoints.Answer(new TrackerGate<PackOutcome>.Unreachable())), Is.EqualTo(404));
        });

    [Test]
    public void Should_Answer403_When_TheCallerMayNotWorkOnTheSheets() =>
        Assert.That(StatusOf(PackEndpoints.Answer(new TrackerGate<PackOutcome>.Denied())), Is.EqualTo(403));
}
