using Tcms.Http.Contract;
using Tcms.Tracker.Releases;
using Tcms.Tracker.Releases.Packs;
using Tcms.Tracker.Releases.Runbooks;
using Tcms.Tracker.Releases.Runs;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using RunRef = Tcms.Http.Contract.RunRef;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>Plan 045: what the reads of a release and of its packs show of the runs.</summary>
[TestFixture]
public sealed class ReleaseContentsRunTests
{
    private static readonly DateTime Finished = new(2026, 12, 23, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Guid RunOne = new("01900000-0000-7000-8000-000000000101");
    private static readonly Guid RunTwo = new("01900000-0000-7000-8000-000000000102");
    private static readonly Guid Refund = new("01900000-0000-7000-8000-000000000201");
    private static readonly Guid LateRefund = new("01900000-0000-7000-8000-000000000202");
    private static readonly UserRef Nora = new(null, "Nora", "nora@acme.test", new Guid("01900000-0000-7000-8000-0000000000b1"));

    private static RunReport Report(
        int number,
        RunIssueResult result,
        RunWaitingReason? waiting = null,
        CheckedSurface? surface = CheckedSurface.SCREEN) =>
        new(number == 1 ? RunOne : RunTwo, number, surface, new ReportedRun(Finished.AddHours(number), result, waiting));

    private static LiveRunbookTest Test(Guid id, string key, params CarriedCheck[] carries) =>
        new(id, key, $"Title of {key}", "Do it.", carries);

    [Test]
    public void Should_MarkNothing_When_NoFinishedRunReportedOnTheIssue() => Assert.That(RunMarkRules.Of([], null), Is.Null);

    [Test]
    public void Should_MarkTheNewestRun_When_SeveralReportedOnTheIssue() =>
        Assert.That(
            RunMarkRules.Of([Report(2, RunIssueResult.PASS, surface: CheckedSurface.API_ONLY), Report(1, RunIssueResult.PASS)], null),
            Is.EqualTo(new RunMark(CheckedSurface.API_ONLY, null, 2, RunIssueResult.PASS, RunTwo, null)));

    [Test]
    public void Should_SayWhyTheIssueWaits_When_TheNewestRunHeldIt() =>
        Assert.That(
            RunMarkRules.Of([Report(1, RunIssueResult.FAIL, RunWaitingReason.FAILED)], null),
            Is.EqualTo(new RunMark(CheckedSurface.SCREEN, null, 1, RunIssueResult.FAIL, RunOne, RunWaitingReason.FAILED)));

    [Test]
    public void Should_NoLongerWait_When_APersonAnsweredAfterTheRun() =>
        Assert.That(
            RunMarkRules.Of([Report(1, RunIssueResult.FAIL, RunWaitingReason.FAILED)], Finished.AddHours(2))?.Waiting,
            Is.Null);

    [Test]
    public void Should_KeepTheEarlierWait_When_ANewerRunOnlyReadNotTested()
    {
        var mark = RunMarkRules.Of(
            [
                Report(1, RunIssueResult.PASS, RunWaitingReason.PERSON_VERDICT),
                Report(2, RunIssueResult.NOT_TESTED, surface: null),
            ],
            null);

        Assert.That(
            mark,
            Is.EqualTo(new RunMark(null, null, 2, RunIssueResult.NOT_TESTED, RunTwo, RunWaitingReason.PERSON_VERDICT)));
    }

    [Test]
    public void Should_EndTheEarlierWait_When_ANewerRunPassedTheIssue() =>
        Assert.That(
            RunMarkRules.Of(
                [Report(1, RunIssueResult.PASS, RunWaitingReason.PERSON_VERDICT), Report(2, RunIssueResult.PASS)], null)?.Waiting,
            Is.Null);

    [Test]
    public void Should_NameTheRunThatFailed_When_ALaterPassWaitsBesideItsFailure()
    {
        var mark = RunMarkRules.Of(
            [
                Report(1, RunIssueResult.FAIL, RunWaitingReason.FAILED),
                Report(2, RunIssueResult.PASS, RunWaitingReason.EARLIER_FAILURE),
            ],
            null);

        Assert.That(
            (mark?.Number, mark?.Waiting, mark?.FailedRun),
            Is.EqualTo(((int?)2, (RunWaitingReason?)RunWaitingReason.EARLIER_FAILURE, new RunRef(1, RunOne))));
    }

    [Test]
    public void Should_NameNoEarlierRun_When_ANewerFailureReplacedTheFirst()
    {
        var mark = RunMarkRules.Of(
            [
                Report(1, RunIssueResult.FAIL, RunWaitingReason.FAILED),
                Report(2, RunIssueResult.FAIL, RunWaitingReason.FAILED),
            ],
            null);

        Assert.That(
            (mark?.Waiting, mark?.FailedRun), Is.EqualTo(((RunWaitingReason?)RunWaitingReason.FAILED, (RunRef?)null)));
    }

    [TestCase(new string[0], 0, false)]
    [TestCase(new[] { "FINISHED", "ABANDONED" }, 2, false)]
    [TestCase(new[] { "ABANDONED", "FINISHED", "RUNNING" }, 3, true)]
    public void Should_CountEveryRunOfThePart_When_TheAreaIsRead(string[] statuses, int count, bool running)
    {
        var area = ReleaseContentsReader.AreaOf(null, 1, null, [], 0, statuses, new Dictionary<Guid, UserRef>());

        Assert.That((area.RunCount, area.Running), Is.EqualTo((count, running)));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Should_NameTheRunAsTheCheckDoes_When_AVerdictIsSummarised(bool byRun)
    {
        var release = ReleaseRow.Create(Guid.Empty, Guid.Empty, Guid.Empty, Guid.Empty, "2.4.0", null, null, Guid.Empty, Finished);
        var check = ReleaseCheckRow.Verdict(
            Guid.Empty, Guid.Empty, Guid.Empty, Refund,
            new RecordedVerdict(TestVerdictResult.PASS, CheckedSurface.SCREEN, null), null, Nora.Id, Finished);
        check.NameRun(RunOne, byRun);

        var summary = ReleaseContentsReader.SummaryOf(
            check, release, "Backend", 0, 4, null, new Dictionary<Guid, UserRef> { [Nora.Id] = Nora });

        Assert.That((summary.ByRun, summary.RunId, summary.RunNumber), Is.EqualTo((byRun, (Guid?)RunOne, (int?)4)));
    }

    [Test]
    public void Should_ListEachCheckWithTheTestsThatCarryItForTheIssue_When_TheEntryHasChecks()
    {
        CheckLine[] lines = [new("c1", "A refund over 500 needs a second approver."), new("c2", "Nobody carries this.")];
        LiveRunbookTest[] tests =
        [
            Test(Refund, "T1", new CarriedCheck("c1", null, "PAY-1")),
            Test(LateRefund, "T2", new CarriedCheck("c1", null, "PAY-9")),
            Test(RunOne, "T3", new CarriedCheck("c2", null, "PAY-2"), new CarriedCheck(null, null, "PAY-1")),
        ];
        var latest = new Dictionary<Guid, LatestTestResult> { [Refund] = new(RunResultOutcome.FAILED, RunTwo, 2) };

        var checks = PackRules.ChecksOf(lines, new HashSet<string> { "PAY-1", "PAY-9" }, tests, latest);

        Assert.Multiple(() =>
        {
            Assert.That(
                checks.Select(check => (check.CheckId, check.Text)),
                Is.EqualTo(new[] { ("c1", "A refund over 500 needs a second approver."), ("c2", "Nobody carries this.") }));
            Assert.That(
                checks[0].Tests,
                Is.EqualTo(new[]
                {
                    new PackCheckTest("T1", RunResultOutcome.FAILED, RunTwo, 2, Refund, "Title of T1"),
                    new PackCheckTest("T2", null, null, null, LateRefund, "Title of T2"),
                }),
                "a task's test counts for its story, and a test no run reported has no result");
            Assert.That(checks[1].Tests, Is.Empty, "another issue's check and a carry of the whole issue carry no line");
        });
    }

    [Test]
    public void Should_HaveNoChecks_When_TheEntryHasNoCheckLine() =>
        Assert.That(
            PackRules.ChecksOf([], new HashSet<string> { "PAY-1" }, [], new Dictionary<Guid, LatestTestResult>()), Is.Empty);
}
