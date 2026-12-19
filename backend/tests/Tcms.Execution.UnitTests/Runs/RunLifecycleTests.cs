using Tcms.Execution.Runs;

namespace Tcms.Execution.UnitTests.Runs;

[TestFixture]
public sealed class RunLifecycleTests
{
    [TestCase("NOT_STARTED", "ABORTED", false, "ABORTED")]
    [TestCase("IN_PROGRESS", "COMPLETED", true, "COMPLETED")]
    [TestCase("IN_PROGRESS", "ABORTED", true, "ABORTED")]
    [TestCase("COMPLETED", "IN_PROGRESS", true, "IN_PROGRESS")]
    [TestCase("COMPLETED", "NOT_STARTED", true, "IN_PROGRESS")]
    [TestCase("ABORTED", "IN_PROGRESS", false, "NOT_STARTED")]
    public void Should_Move_When_TheTransitionIsLegal(string current, string requested, bool started, string target) =>
        Assert.That(RunLifecycle.Decide(current, requested, started), Is.EqualTo(new RunLifecycle.Decision.Move(target)));

    [TestCase("COMPLETED", "COMPLETED", true)]
    [TestCase("ABORTED", "ABORTED", false)]
    [TestCase("IN_PROGRESS", "NOT_STARTED", true)]
    [TestCase("NOT_STARTED", "IN_PROGRESS", false)]
    public void Should_ChangeNothing_When_TheRunAlreadyHoldsTheTarget(string current, string requested, bool started) =>
        Assert.That(RunLifecycle.Decide(current, requested, started), Is.EqualTo(new RunLifecycle.Decision.Unchanged()));

    [TestCase("COMPLETED", "ABORTED", "This run has already ended. Reopen it before recording a different outcome.")]
    [TestCase("ABORTED", "COMPLETED", "This run has already ended. Reopen it before recording a different outcome.")]
    [TestCase("NOT_STARTED", "COMPLETED", "Nothing has been recorded in this run yet, so it cannot be completed. Abort it instead.")]
    public void Should_Refuse_When_TheRunCannotChangeThatWay(string current, string requested, string message) =>
        Assert.That(RunLifecycle.Decide(current, requested, false), Is.EqualTo(new RunLifecycle.Decision.Refused(message)));

    [TestCase(" completed ", "COMPLETED")]
    [TestCase("aborted", "ABORTED")]
    [TestCase("In_Progress", "IN_PROGRESS")]
    [TestCase("NOT_STARTED", "NOT_STARTED")]
    [TestCase("DONE", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    public void Should_ReadTheStatusNamed_When_ItIsOneOfTheFour(string? submitted, string? status) =>
        Assert.That(RunLifecycle.Parse(submitted), Is.EqualTo(status));

    [TestCase("COMPLETED", "run.closed")]
    [TestCase("ABORTED", "run.aborted")]
    [TestCase("IN_PROGRESS", "run.reopened")]
    [TestCase("NOT_STARTED", "run.reopened")]
    public void Should_NameTheAuditActionByWhereTheRunLanded(string target, string action) =>
        Assert.That(RunLifecycle.ActionFor(target), Is.EqualTo(action));
}
