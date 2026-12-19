using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>An epic's completion and the basis beside it. Ports the Java <c>tracker.CompletionTest</c>.</summary>
[TestFixture]
public sealed class CompletionTests
{
    private static CountedIssue Done(double? hours) => new(true, IssueStatusKind.DONE, hours);

    private static CountedIssue Open(double? hours) => new(true, IssueStatusKind.NOT_STARTED, hours);

    private static CountedIssue InProgress(double? hours) => new(true, IssueStatusKind.IN_PROGRESS, hours);

    private static CountedIssue Spike(double? hours) => new(false, IssueStatusKind.NOT_STARTED, hours);

    [Test]
    public void Should_BeZeroOfZeroByCount_When_NothingIsCounted()
    {
        var completion = Completion.Of([]);

        Assert.That(
            (completion.Percent, completion.Basis, completion.Total), Is.EqualTo((0, IssueCompletionBasis.COUNT, 0)));
    }

    [Test]
    public void Should_CountIssues_When_OneCountedIssueLacksAnEstimate()
    {
        var completion = Completion.Of([Done(8), Done(4), Open(null), Open(6)]);

        Assert.That(
            (completion.Basis, completion.Percent, completion.Done, completion.Total),
            Is.EqualTo((IssueCompletionBasis.COUNT, 50, 2, 4)));
    }

    [Test]
    public void Should_WeighByHours_When_EveryCountedIssueCarriesAnEstimate()
    {
        var completion = Completion.Of([Done(8), Done(4), Open(6), Open(2)]);

        Assert.That(
            (completion.Basis, completion.Percent, completion.EstimatedHoursDone, completion.EstimatedHoursTotal),
            Is.EqualTo((IssueCompletionBasis.ESTIMATE, 60, (double?)12, (double?)20)));
    }

    [Test]
    public void Should_LeaveSpikesOutOfBothHalvesAndOfTheBasis_When_ASpikeHasNoEstimate()
    {
        var completion = Completion.Of([Done(8), Open(2), Spike(null)]);

        Assert.That(
            (completion.Total, completion.ExcludedSpikes, completion.Basis, completion.Percent),
            Is.EqualTo((2, 1, IssueCompletionBasis.ESTIMATE, 80)));
    }

    [Test]
    public void Should_SayHowManyItLeftOut_When_OnlySpikesSitUnderTheEpic()
    {
        var completion = Completion.Of([Spike(3), Spike(null)]);

        Assert.That((completion.Total, completion.Percent, completion.ExcludedSpikes), Is.EqualTo((0, 0, 2)));
    }

    [Test]
    public void Should_GiveNoPartialCredit_When_WorkIsInProgress() =>
        Assert.That(Completion.Of([InProgress(8), InProgress(8)]).Percent, Is.Zero);

    [Test]
    public void Should_CountABugAsUnfinished_When_ItIsNotDone() =>
        Assert.That(Completion.Of([Done(4), Open(4)]).Percent, Is.EqualTo(50));

    [TestCase(1.0, 1.0, 1.0, 33)]
    [TestCase(999.0, 0.5, 0.0, 99)]
    public void Should_TruncateTowardNotDone_When_TheShareIsNotWhole(double done, double open, double other, int percent) =>
        Assert.That(Completion.Of([Done(done), Open(open), Open(other)]).Percent, Is.EqualTo(percent));

    [Test]
    public void Should_StayByHoursWithoutDividing_When_EveryEstimateIsZero()
    {
        var completion = Completion.Of([Done(0), Open(0)]);

        Assert.That((completion.Basis, completion.Percent), Is.EqualTo((IssueCompletionBasis.ESTIMATE, 0)));
    }
}
