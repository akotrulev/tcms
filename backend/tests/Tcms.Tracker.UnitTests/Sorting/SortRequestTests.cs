using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Sorting;
using Tcms.Tracker.UnitTests.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.UnitTests.Sorting;

[TestFixture]
public sealed class SortRequestTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    private static readonly IOutbox Outbox = Substitute.For<IOutbox>();

    private static IssueRow Issue(IReadOnlyList<AcceptanceCriteria>? criteria = null) =>
        IssueRows.Of(new IssueEdit("Refunds fail", null, criteria ?? [], Priority.MEDIUM, null, null, null, null, null));

    private static ReleaseSlot Release(ReleaseStatus status) => new(Guid.Empty, Guid.Empty, "1.0.0", status);

    [Test]
    public void Should_StartWaiting_When_TheIssueIsInNoRelease()
    {
        var issue = Issue();
        var version = issue.LockVersion;

        var marked = SortRequest.Mark(issue, null, Now, Outbox);

        Assert.Multiple(() =>
        {
            Assert.That(marked, Is.True);
            Assert.That(issue.SortRequestedAt, Is.EqualTo(Now.UtcDateTime));
            Assert.That(SortRequest.IsWaiting(issue), Is.True);
            Assert.That(issue.LockVersion, Is.EqualTo(version), "queueing refuses nobody's edit");
        });
    }

    [Test]
    public void Should_StartWaiting_When_TheReleaseIsOpen() =>
        Assert.That(SortRequest.Mark(Issue(), Release(ReleaseStatus.OPEN), Now, Outbox), Is.True);

    [TestCase(ReleaseStatus.CUT)]
    [TestCase(ReleaseStatus.CLOSED)]
    public void Should_WriteNothing_When_TheReleaseIsFrozen(ReleaseStatus status)
    {
        var issue = Issue();

        var marked = SortRequest.Mark(issue, Release(status), Now, Outbox);

        Assert.Multiple(() =>
        {
            Assert.That(marked, Is.False);
            Assert.That(issue.SortRequestedAt, Is.Null);
            Assert.That(SortRequest.IsWaiting(issue), Is.False);
        });
    }

    [Test]
    public void Should_StopWaiting_When_ThreeRunsTookIt()
    {
        var issue = Issue();
        SortRequest.Mark(issue, null, Now, Outbox);
        issue.CountSortAttempt();
        issue.CountSortAttempt();
        var afterTwo = SortRequest.IsWaiting(issue);
        issue.CountSortAttempt();

        Assert.That((afterTwo, SortRequest.IsWaiting(issue)), Is.EqualTo((true, false)));
    }

    [Test]
    public void Should_CountRunsAfresh_When_MarkedAgain()
    {
        var issue = Issue();
        SortRequest.Mark(issue, null, Now, Outbox);
        issue.CountSortAttempt();

        SortRequest.Mark(issue, null, Now.AddMinutes(1), Outbox);

        Assert.Multiple(() =>
        {
            Assert.That(issue.SortAttempts, Is.Zero);
            Assert.That(issue.SortRequestedAt, Is.EqualTo(Now.AddMinutes(1).UtcDateTime));
        });
    }

    [Test]
    public void Should_ReadTheSameText_When_OnlyACriterionIsTicked()
    {
        var issue = Issue([new AcceptanceCriteria(false, Guid.Empty, 0, "A refund succeeds")]);
        var ticked = Issue([new AcceptanceCriteria(true, Guid.Parse("0193f000-0000-7000-8000-0000000b3201"), 0, "A refund succeeds")]);
        var reworded = Issue([new AcceptanceCriteria(false, Guid.Empty, 0, "A refund fails")]);

        Assert.Multiple(() =>
        {
            Assert.That(SortedText.Of(ticked), Is.EqualTo(SortedText.Of(issue)));
            Assert.That(SortedText.Of(reworded), Is.Not.EqualTo(SortedText.Of(issue)));
        });
    }
}
