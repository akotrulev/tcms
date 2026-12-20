using Microsoft.AspNetCore.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Attachments;

namespace Tcms.Tracker.UnitTests.Attachments;

[TestFixture]
public sealed class AttachmentAnswerTests
{
    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    [Test]
    public void Should_Answer201_When_ADraftIsStored()
    {
        var draft = new Attachment(null, "image/png", "shot.png", default, 3, DateTimeOffset.UnixEpoch, null, string.Empty);

        Assert.That(StatusOf(UploadEndpoints.Answer(new TrackerGate<Attachment>.Allowed(draft))), Is.EqualTo(201));
    }

    [Test]
    public void Should_Answer403_When_UploadingIsDenied() =>
        Assert.That(StatusOf(UploadEndpoints.Answer(new TrackerGate<Attachment>.Denied())), Is.EqualTo(403));

    [Test]
    public void Should_Answer404_When_TheUploadsProjectIsUnreachable() =>
        Assert.That(StatusOf(UploadEndpoints.Answer(new TrackerGate<Attachment>.Unreachable())), Is.EqualTo(404));

    [Test]
    public void Should_Answer409_When_AnIdIsNotTheCallersDraft() =>
        Assert.That(
            StatusOf(IssueAttachmentEndpoints.Answer(
                new TrackerGate<DraftClaim>.Allowed(new DraftClaim.NotYourDraft()))),
            Is.EqualTo(409));

    [Test]
    public void Should_Answer400_When_TheIdsAreRefused() =>
        Assert.That(
            StatusOf(IssueAttachmentEndpoints.Answer(
                new TrackerGate<DraftClaim>.Allowed(new DraftClaim.Invalid(FieldErrors.One("draftIds", "Send one."))))),
            Is.EqualTo(400));

    [Test]
    public void Should_Answer403_When_AttachingIsDenied() =>
        Assert.That(StatusOf(IssueAttachmentEndpoints.Answer(new TrackerGate<DraftClaim>.Denied())), Is.EqualTo(403));

    [Test]
    public void Should_Answer404_When_TheClaimingIssueIsUnreachable() =>
        Assert.That(StatusOf(IssueAttachmentEndpoints.Answer(new TrackerGate<DraftClaim>.Unreachable())), Is.EqualTo(404));

    [Test]
    public void Should_Answer204_When_AFileIsRemoved() =>
        Assert.That(StatusOf(IssueAttachmentEndpoints.Answer(FileRemoval.Removed)), Is.EqualTo(204));

    [Test]
    public void Should_Answer403_When_RemovingIsForbidden() =>
        Assert.That(StatusOf(IssueAttachmentEndpoints.Answer(FileRemoval.Forbidden)), Is.EqualTo(403));

    [Test]
    public void Should_Answer404_When_ThereIsNoSuchFile() =>
        Assert.That(StatusOf(IssueAttachmentEndpoints.Answer(FileRemoval.NotFound)), Is.EqualTo(404));
}
