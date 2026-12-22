using Microsoft.AspNetCore.Http;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>What the preview, cut and contents routes answer for each outcome, and the outcome the cut's span is tagged with.</summary>
[TestFixture]
public sealed class ReleaseCutAnswerTests
{
    private static readonly ReleaseContents Contents = new(
        null, [], [], null, null, [], [], Guid.Empty, Guid.Empty, "Web", ReleaseStatus.OPEN, "2.4.0");

    private static TrackerGate<CutOutcome> Allowed(CutOutcome outcome) => new TrackerGate<CutOutcome>.Allowed(outcome);

    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    private static string? TypeOf(IResult result) => (result as ProblemResult)?.Problem.Type;

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return new TestCaseData(new CutDecision.NotOpen(), 422, "release-not-open").SetArgDisplayNames("NotOpen");
        yield return new TestCaseData(new CutDecision.Changed(), 409, "release-changed").SetArgDisplayNames("Changed");
        yield return new TestCaseData(new CutDecision.Empty(), 422, "release-empty").SetArgDisplayNames("Empty");
        yield return new TestCaseData(new CutDecision.VersionTaken("2.5.0"), 409, "release-version-taken").SetArgDisplayNames("Taken");
    }

    [TestCaseSource(nameof(Refusals))]
    public void Should_AnswerTheRefusalsProblem_When_TheRulesRefuse(object reason, int status, string type)
    {
        var answer = ReleaseCutEndpoints.Answer(Allowed(new CutOutcome.Refused((CutDecision)reason)));

        Assert.Multiple(() =>
        {
            Assert.That(StatusOf(answer), Is.EqualTo(status));
            Assert.That(TypeOf(answer), Does.EndWith(type));
        });
    }

    [Test]
    public void Should_Answer400OnTheField_When_TheBodyIsRefused()
    {
        var answer = ReleaseCutEndpoints.Answer(
            Allowed(new CutOutcome.Refused(new CutDecision.Invalid(FieldErrors.One("holdBack", "no")))));

        Assert.That(((ProblemResult)answer).Problem.Errors?.Keys, Is.EqualTo(new[] { "holdBack" }));
    }

    [Test]
    public async Task Should_AnswerNotImplemented_When_TheCutNamesFurtherReleases()
    {
        var body = new CutBody([], [], null, null, [new CutRef([], null, null, Guid.Empty, [])]);

        var answer = await ReleaseCutEndpoints.CutAsync(Guid.Empty, body, new DefaultHttpContext(), null!, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(StatusOf(answer), Is.EqualTo(501));
            Assert.That(TypeOf(answer), Is.EqualTo("not-implemented"));
        });
    }

    private static IEnumerable<TestCaseData> Outcomes()
    {
        yield return new TestCaseData(new CutOutcome.Gone(), 404).SetArgDisplayNames("Gone");
        yield return new TestCaseData(new CutOutcome.Stale(), 409).SetArgDisplayNames("Stale");
        yield return new TestCaseData(new CutOutcome.Previewed(new CutPreview(Contents, [], [], "2.5.0", 0, [])), 200)
            .SetArgDisplayNames("Previewed");
    }

    [TestCaseSource(nameof(Outcomes))]
    public void Should_AnswerTheOutcomesStatus_When_TheCallerMayCut(object outcome, int status) =>
        Assert.That(StatusOf(ReleaseCutEndpoints.Answer(Allowed((CutOutcome)outcome))), Is.EqualTo(status));

    [Test]
    public void Should_Answer403_When_TheCallerMayNotCut() =>
        Assert.That(StatusOf(ReleaseCutEndpoints.Answer(new TrackerGate<CutOutcome>.Denied())), Is.EqualTo(403));

    [Test]
    public void Should_Answer404_When_TheReleaseIsUnreachable() =>
        Assert.That(StatusOf(ReleaseCutEndpoints.Answer(new TrackerGate<CutOutcome>.Unreachable())), Is.EqualTo(404));

    private static IEnumerable<TestCaseData> ContentsGates()
    {
        yield return new TestCaseData(new TrackerGate<ReleaseContents>.Allowed(Contents), 200).SetArgDisplayNames("Allowed");
        yield return new TestCaseData(new TrackerGate<ReleaseContents>.Denied(), 403).SetArgDisplayNames("Denied");
        yield return new TestCaseData(new TrackerGate<ReleaseContents>.Unreachable(), 404).SetArgDisplayNames("Unreachable");
    }

    [TestCaseSource(nameof(ContentsGates))]
    public void Should_AnswerTheGatesStatus_When_ContentsAreRead(object gate, int status) =>
        Assert.That(StatusOf(ReleaseCutEndpoints.Answer((TrackerGate<ReleaseContents>)gate)), Is.EqualTo(status));

    private static IEnumerable<TestCaseData> SpanOutcomes()
    {
        yield return new TestCaseData(Allowed(new CutOutcome.Stale()), "stale").SetArgDisplayNames("Stale");
        yield return new TestCaseData(Allowed(new CutOutcome.Refused(new CutDecision.Empty())), "refused").SetArgDisplayNames("Refused");
        yield return new TestCaseData(new TrackerGate<CutOutcome>.Denied(), "denied").SetArgDisplayNames("Denied");
        yield return new TestCaseData(new TrackerGate<CutOutcome>.Unreachable(), "unreachable").SetArgDisplayNames("Unreachable");
    }

    [TestCaseSource(nameof(SpanOutcomes))]
    public void Should_NameTheOutcomeForTheSpan_When_TheCutDidNotHappen(object gate, string outcome) =>
        Assert.That(ReleaseCutService.OutcomeName((TrackerGate<CutOutcome>)gate), Is.EqualTo(outcome));
}
