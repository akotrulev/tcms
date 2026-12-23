using Tcms.Tracker.Attachments;

namespace Tcms.Tracker.UnitTests.Attachments;

/// <summary>Plan 045: where a run result's file is served, and when it may be removed.</summary>
[TestFixture]
public sealed class RunFilesTests
{
    [Test]
    public void Should_ServeAFileOnItsRunsPath_When_ItsAddressIsMade() =>
        Assert.That(
            RunFiles.Url(
                new Guid("01900000-0000-7000-8000-0000000000a1"),
                new Guid("01900000-0000-7000-8000-0000000000b1"),
                new Guid("01900000-0000-7000-8000-0000000000c1")),
            Is.EqualTo(
                "/api/v1/releases/01900000-0000-7000-8000-0000000000a1/runbook-runs/"
                + "01900000-0000-7000-8000-0000000000b1/attachments/01900000-0000-7000-8000-0000000000c1/content"));

    [TestCase(true, true)]
    [TestCase(true, false)]
    public void Should_KeepTheFile_When_TheReleaseIsClosed(bool closed, bool mayRemove) =>
        Assert.That(RunFiles.Refusal(closed, mayRemove), Is.EqualTo(FileRemoval.Frozen));

    [Test]
    public void Should_RefuseTheCaller_When_TheFileIsNotTheirsToRemove() =>
        Assert.That(RunFiles.Refusal(closed: false, mayRemove: false), Is.EqualTo(FileRemoval.Forbidden));

    [Test]
    public void Should_Remove_When_TheReleaseIsNotClosedAndTheCallerMay() =>
        Assert.That(RunFiles.Refusal(closed: false, mayRemove: true), Is.Null);
}
