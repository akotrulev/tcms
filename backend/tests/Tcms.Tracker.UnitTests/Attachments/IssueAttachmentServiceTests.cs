using Tcms.Tracker.Attachments;

namespace Tcms.Tracker.UnitTests.Attachments;

/// <summary>The service's two rules that need no database; the rest is proven over HTTP by the plan 035 acceptance tests.</summary>
[TestFixture]
public sealed class IssueAttachmentServiceTests
{
    [TestCase(true, true, false, true)]
    [TestCase(true, false, false, false)]
    [TestCase(false, true, false, false)]
    [TestCase(false, false, true, true)]
    [TestCase(true, false, true, true)]
    public void Should_LetOnlyTheContributingUploaderOrAManagerRemove_When_AFileIsTakenDown(
        bool uploader, bool contributes, bool manages, bool allowed) =>
        Assert.That(IssueAttachmentService.MayRemove(uploader, contributes, manages), Is.EqualTo(allowed));

    [TestCase(1)]
    [TestCase(20)]
    public void Should_TakeTheIds_When_ThereAreOneToTwenty(int count) =>
        Assert.That(IssueAttachmentService.Takes(Ids(count)), Is.True);

    [TestCase(0)]
    [TestCase(21)]
    public void Should_RefuseTheIds_When_TheirNumberIsOutOfRange(int count) =>
        Assert.That(IssueAttachmentService.Takes(Ids(count)), Is.False);

    [Test]
    public void Should_RefuseTheIds_When_NoneAreSent() =>
        Assert.That(IssueAttachmentService.Takes(null), Is.False);

    private static List<Guid> Ids(int count) =>
        Enumerable.Range(1, count).Select(number => new Guid($"0193c000-0000-7000-8000-{number:D12}")).ToList();
}
