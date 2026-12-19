using Microsoft.AspNetCore.Http;
using Tcms.Http;
using Tcms.Tracker.Workflow;

namespace Tcms.Tracker.UnitTests.Workflow;

/// <summary>What the workflow and transition outcomes are on the wire.</summary>
[TestFixture]
public sealed class WorkflowAnswerTests
{
    private static (int? Status, string? Title, string? Detail) Read(IResult result)
    {
        var problem = (result as ProblemResult)?.Problem;
        return (((IStatusCodeHttpResult)result).StatusCode, problem?.Title, problem?.Detail);
    }

    private static IResult Allowed(WorkflowOutcome outcome) =>
        WorkflowEndpoints.Answer(new TrackerGate<WorkflowOutcome>.Allowed(outcome));

    private static IResult Allowed(TransitionOutcome outcome) =>
        TransitionEndpoints.Answer(new TrackerGate<TransitionOutcome>.Allowed(outcome));

    [TestCase(1, "1 issue is in New.")]
    [TestCase(3, "3 issues are in New.")]
    public void Should_CountTheWorkHeld_When_ARemovedStatusIsInUse(long count, string opening) =>
        Assert.That(Read(Allowed(new WorkflowOutcome.StatusInUse("New", count))).Detail, Does.StartWith(opening));

    [Test]
    public void Should_Answer422NamingBoth_When_TwoStatusesAreBlocking()
    {
        var answer = Read(Allowed(new WorkflowOutcome.TwoBlockingStatuses(["Blocked", "Rework"])));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Status, Is.EqualTo(422));
            Assert.That(answer.Detail, Does.StartWith("Blocked and Rework are both marked"));
        });
    }

    [Test]
    public void Should_Answer403WithTheControllersSentence_When_TheWorkflowWriteIsDenied() =>
        Assert.That(
            Read(WorkflowEndpoints.Answer(new TrackerGate<WorkflowOutcome>.Denied())).Detail,
            Is.EqualTo("You do not have permission to change this project's workflow."));

    [Test]
    public void Should_Answer404_When_TheWorkflowsProjectIsUnreachable() =>
        Assert.That(Read(WorkflowEndpoints.Answer(new TrackerGate<WorkflowOutcome>.Unreachable())).Status, Is.EqualTo(404));

    [Test]
    public void Should_Answer409_When_TheIssueMovedUnderTheCaller() =>
        Assert.That(Read(Allowed(new TransitionOutcome.Stale())).Status, Is.EqualTo(409));

    [Test]
    public void Should_Answer403_When_TheMoveIsDenied() =>
        Assert.That(Read(TransitionEndpoints.Answer(new TrackerGate<TransitionOutcome>.Denied())).Status, Is.EqualTo(403));

    [Test]
    public void Should_Answer404_When_TheMovedIssueIsUnreachable() =>
        Assert.That(Read(TransitionEndpoints.Answer(new TrackerGate<TransitionOutcome>.Unreachable())).Status, Is.EqualTo(404));
}
