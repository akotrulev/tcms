using Tcms.Tracker.Releases.Runbooks;
using Tcms.Tracker.Releases.Runs;
using RunbookRevisionRow = Tcms.Tracker.Persistence.RunbookRevision;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>Plan 045: which of a run's results a verdict's <c>runEvidence</c> shows.</summary>
[TestFixture]
public sealed class IssueViewsRunEvidenceTests
{
    private static readonly Guid Refund = new("01900000-0000-7000-8000-000000000301");
    private static readonly Guid RefundTask = new("01900000-0000-7000-8000-000000000302");
    private static readonly Guid Receipt = new("01900000-0000-7000-8000-000000000303");

    private static RunbookRevisionRow Carrying(params Guid[] issues) =>
        RunbookRevisionRow.OfTest(
            Guid.Empty, Guid.Empty, Guid.Empty, Guid.Empty, "Late refund", "Day 31.",
            RevisionColumns.ToJson(issues.Select(issue => new StoredCarry(issue, null, null)).ToList()), "[]", Guid.Empty,
            byToken: false, DateTimeOffset.UnixEpoch);

    [Test]
    public void Should_ShowTheResult_When_ItsTestCarriesTheIssueAmongOthers() =>
        Assert.That(RunReader.CarriesAny(Carrying(Receipt, Refund), [Refund]), Is.True);

    [Test]
    public void Should_ShowTheResult_When_ItsTestCarriesATaskUnderTheIssue() =>
        Assert.That(RunReader.CarriesAny(Carrying(RefundTask), [RefundTask, Refund]), Is.True);

    [Test]
    public void Should_LeaveTheResultOut_When_ItsTestCarriesAnotherIssueOrNone() =>
        Assert.Multiple(() =>
        {
            Assert.That(RunReader.CarriesAny(Carrying(Receipt), [Refund]), Is.False, "another issue");
            Assert.That(RunReader.CarriesAny(Carrying(), [Refund]), Is.False, "a test that carries nothing");
        });
}
