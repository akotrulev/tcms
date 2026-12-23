using Tcms.Http.Contract;
using Tcms.Tracker.Persistence;
using Tcms.Tracker.Releases.Findings;

namespace Tcms.Tracker.UnitTests.Releases.Findings;

/// <summary>Plan 046 §2: the report as the bug's description and the comment's text.</summary>
[TestFixture]
public sealed class BugReportTextTests
{
    private static readonly Guid Id = new("01900000-0000-7000-8000-0000000000a1");
    private static readonly Guid Image = new("01900000-0000-7000-8000-0000000000e1");
    private static readonly Guid Log = new("01900000-0000-7000-8000-0000000000e2");

    private static ReleaseFinding Finding(
        string? steps = "1. Refund.",
        string? expected = "A second approver.",
        string? decidedBy = "FI-12 criterion 1",
        string? actual = "Sent at once.",
        string? environment = "stage",
        string? build = "2.4.0+318",
        string? account = "tester.anna",
        string? noFileReason = "Seen on screen.")
    {
        var finding = ReleaseFinding.Record(
            Id, Id, Id, Id, Id, 3, Id, byToken: false, idempotencyKey: null, DateTimeOffset.UnixEpoch);
        finding.Write(
            new FindingContent(
                "Refund asks no approver", FindingKind.BUG, null, steps, expected, decidedBy, actual, environment, build,
                account, noFileReason, null, null, false, null, null, []),
            null, null);
        return finding;
    }

    private static string Text(ReleaseFinding finding, params (Guid, string, string)[] files) =>
        BugReportText.Of(finding, "FI-12", "Backend", "2.4.0", files);

    [Test]
    public void Should_WriteEverySectionInOrder_When_TheReportIsFull() =>
        Assert.That(
            Text(Finding(), (Image, "total.png", "image/png"), (Log, "api.log", "text/plain")),
            Is.EqualTo(
                """
                ## Steps to reproduce
                1. Refund.

                ## Expected result
                A second approver.

                Source: FI-12 criterion 1

                ## Actual result
                Sent at once.

                ## Environment
                stage · build 2.4.0+318 · account: tester.anna

                ## Evidence
                ![total.png](attachment:01900000-0000-7000-8000-0000000000e1)
                [api.log](attachment:01900000-0000-7000-8000-0000000000e2)

                Found while testing FI-12 in Backend 2.4.0 (finding 3).
                """.ReplaceLineEndings("\n")));

    [Test]
    public void Should_SayWhyThereIsNoFile_When_ThereIsNone() =>
        Assert.That(Text(Finding()), Does.Contain("## Evidence\nNo file: Seen on screen.\n\n"));

    [Test]
    public void Should_LeaveEveryEmptySectionOut_When_NothingIsFilledIn() =>
        Assert.That(
            BugReportText.Of(
                Finding(null, null, null, null, null, null, null, null), null, "Backend", "2.4.0", []),
            Is.EqualTo("Found while testing Backend 2.4.0 (finding 3)."));

    [Test]
    public void Should_NameWhatDecidesIt_When_NothingWasExpected() =>
        Assert.That(Text(Finding(expected: null)), Does.Contain("## Expected result\nSource: FI-12 criterion 1\n\n"));

    [Test]
    public void Should_NameNoSource_When_NothingDecidesIt() =>
        Assert.That(Text(Finding(decidedBy: null)), Does.Contain("## Expected result\nA second approver.\n\n## Actual result"));

    [Test]
    public void Should_NameOnlyWhatIsThere_When_TheEnvironmentIsPartlyFilledIn() =>
        Assert.That(
            Text(Finding(environment: null, account: null)), Does.Contain("## Environment\nbuild 2.4.0+318\n\n"));

    [Test]
    public void Should_KeepTheLinkWhole_When_AFileNameHasBrackets() =>
        Assert.That(
            Text(Finding(), (Log, @"a[1]\b.log", "text/plain")),
            Does.Contain(@"[a\[1\]\\b.log](attachment:01900000-0000-7000-8000-0000000000e2)"));
}
