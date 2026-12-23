using Microsoft.AspNetCore.Http;
using Tcms.Http;
using Tcms.Tracker.Releases;
using Tcms.Tracker.Releases.Runs;

namespace Tcms.Tracker.UnitTests.Releases.Runs;

/// <summary>Plan 045: what each run route answers for each outcome of its service.</summary>
[TestFixture]
public sealed class RunAnswerTests
{
    private static IResult Allowed(object outcome) =>
        RunEndpoints.Answer(new TrackerGate<RunbookRunOutcome>.Allowed((RunbookRunOutcome)outcome));

    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    private static IEnumerable<TestCaseData> Successes()
    {
        yield return Case(new RunbookRunOutcome.Listed([]), 200);
        yield return Case(new RunbookRunOutcome.Read(null!), 200);
        yield return Case(new RunbookRunOutcome.Started(null!), 201);
        yield return Case(new RunbookRunOutcome.Reported(null!), 200);
        yield return Case(new RunbookRunOutcome.Finished(null!), 200);
        yield return Case(new RunbookRunOutcome.Confirmed(null!), 200);
        yield return Case(new RunbookRunOutcome.NotFound(), 404);
    }

    private static TestCaseData Case(object outcome, int status) =>
        new TestCaseData(outcome, status).SetArgDisplayNames(outcome.GetType().Name, $"{status}");

    [TestCaseSource(nameof(Successes))]
    public void Should_AnswerTheOutcomesStatus_When_TheCallerWasAllowed(object outcome, int status) =>
        Assert.That(StatusOf(Allowed(outcome)), Is.EqualTo(status));

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return Problem(new RunbookRunOutcome.Invalid(new Dictionary<string, IReadOnlyList<string>>()), 400, null);
        yield return Problem(new RunbookRunOutcome.NotCut(), 422, "release-not-cut");
        yield return Problem(new RunbookRunOutcome.Frozen("Closed."), 422, "release-frozen");
        yield return Problem(new RunbookRunOutcome.AreaOwned("Milo owns it."), 422, "area-owned");
        yield return Problem(new RunbookRunOutcome.AssistantNotAllowed(), 403, "assistant-not-allowed");
        yield return Problem(new RunbookRunOutcome.NotStarter(), 403, null);
        yield return Problem(new RunbookRunOutcome.RunFinished(), 409, "run-finished");
        yield return Problem(new RunbookRunOutcome.NotARunbookTest(), 422, "not-a-runbook-test");
        yield return Problem(new RunbookRunOutcome.NotYourDraft(), 409, "not-your-draft");
        yield return Problem(new RunbookRunOutcome.NotAReleaseIssue(), 422, "not-a-release-issue");
        yield return Problem(new RunbookRunOutcome.PersonRequired(), 403, "person-required");
    }

    private static TestCaseData Problem(object outcome, int status, string? type) =>
        new TestCaseData(outcome, status, type).SetArgDisplayNames(outcome.GetType().Name);

    [TestCaseSource(nameof(Refusals))]
    public void Should_AnswerTheProblem_When_TheRunRefuses(object outcome, int status, string? type)
    {
        var answer = (ProblemResult)Allowed(outcome);

        Assert.That((answer.Problem.Status, answer.Problem.Type), Is.EqualTo((status, type ?? answer.Problem.Type)));
    }

    [Test]
    public void Should_AnswerConflict_When_AnIssueMovedWhileTheRunWasFinished() =>
        Assert.That(((ProblemResult)Allowed(new RunbookRunOutcome.Stale())).Problem.Status, Is.EqualTo(409));

    [Test]
    public void Should_AnswerNotTheIssuesRun_When_AVerdictNamesARunThatDoesNotReportOnIt()
    {
        var answer = (ProblemResult)TestVerdictEndpoints.Answer(
            new TrackerGate<TestVerdictOutcome>.Allowed(new TestVerdictOutcome.NotTheIssuesRun()));

        Assert.That((answer.Problem.Status, answer.Problem.Type), Is.EqualTo((422, "not-the-issues-run")));
    }

    [Test]
    public void Should_AnswerForbidden_When_TheCallerMayNotContribute() =>
        Assert.That(StatusOf(RunEndpoints.Answer(new TrackerGate<RunbookRunOutcome>.Denied())), Is.EqualTo(403));

    [Test]
    public void Should_AnswerNotFound_When_TheReleaseIsUnreachable() =>
        Assert.That(StatusOf(RunEndpoints.Answer(new TrackerGate<RunbookRunOutcome>.Unreachable())), Is.EqualTo(404));
}
