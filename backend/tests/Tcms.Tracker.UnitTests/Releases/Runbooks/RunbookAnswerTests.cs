using Microsoft.AspNetCore.Http;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Runbooks;
using RunbookView = Tcms.Http.Contract.Runbook;

namespace Tcms.Tracker.UnitTests.Releases.Runbooks;

/// <summary>Plan 045: what each runbook route answers for each outcome of its service.</summary>
[TestFixture]
public sealed class RunbookAnswerTests
{
    private static IResult Allowed(object outcome) =>
        RunbookEndpoints.Answer(new TrackerGate<RunbookOutcome>.Allowed((RunbookOutcome)outcome));

    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    private static IEnumerable<TestCaseData> Outcomes()
    {
        yield return Case(new RunbookOutcome.Listed([]), 200);
        yield return Case(new RunbookOutcome.Read(new RunbookView(null, null, null, [])), 200);
        yield return Case(new RunbookOutcome.NotesSaved(null!), 200);
        yield return Case(new RunbookOutcome.TestAdded(null!), 201);
        yield return Case(new RunbookOutcome.TestSaved(null!), 200);
        yield return Case(new RunbookOutcome.History([]), 200);
        yield return Case(new RunbookOutcome.Invalid(new Dictionary<string, IReadOnlyList<string>>()), 400);
        yield return Case(new RunbookOutcome.Full(), 400);
        yield return Case(new RunbookOutcome.Changed(), 409);
        yield return Case(new RunbookOutcome.NotFound(), 404);
    }

    private static TestCaseData Case(object outcome, int status) =>
        new TestCaseData(outcome, status).SetArgDisplayNames(outcome.GetType().Name, $"{status}");

    [TestCaseSource(nameof(Outcomes))]
    public void Should_AnswerTheOutcomesStatus_When_TheCallerWasAllowed(object outcome, int status) =>
        Assert.That(StatusOf(Allowed(outcome)), Is.EqualTo(status));

    [Test]
    public void Should_SayTheRunbookChanged_When_ItWasSavedSinceItWasRead() =>
        Assert.That(((ProblemResult)Allowed(new RunbookOutcome.Changed())).Problem.Type, Is.EqualTo("runbook-changed"));

    [Test]
    public void Should_AnswerForbidden_When_TheCallerMayNotContribute() =>
        Assert.That(StatusOf(RunbookEndpoints.Answer(new TrackerGate<RunbookOutcome>.Denied())), Is.EqualTo(403));

    [Test]
    public void Should_AnswerNotFound_When_TheProjectIsUnreachable() =>
        Assert.That(StatusOf(RunbookEndpoints.Answer(new TrackerGate<RunbookOutcome>.Unreachable())), Is.EqualTo(404));
}
