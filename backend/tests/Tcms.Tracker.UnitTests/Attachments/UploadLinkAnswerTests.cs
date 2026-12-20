using Microsoft.AspNetCore.Http;
using Tcms.Http;
using Tcms.Tracker.Attachments;
using AttachmentView = Tcms.Http.Contract.Attachment;
using UploadLinkView = Tcms.Http.Contract.UploadLink;

namespace Tcms.Tracker.UnitTests.Attachments;

[TestFixture]
public sealed class UploadLinkAnswerTests
{
    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    private static IEnumerable<TestCaseData> Redemptions()
    {
        var file = new AttachmentView(null, "text/plain", "log.txt", default, 3, DateTimeOffset.UnixEpoch, null, string.Empty);
        yield return new TestCaseData(new LinkRedemption.Stored(file), 201).SetArgDisplayNames("stored");
        yield return new TestCaseData(new LinkRedemption.Unknown(), 404).SetArgDisplayNames("unknown");
        yield return new TestCaseData(new LinkRedemption.Expired(), 410).SetArgDisplayNames("expired");
        yield return new TestCaseData(new LinkRedemption.Forbidden(), 403).SetArgDisplayNames("forbidden");
        yield return new TestCaseData(new LinkRedemption.Invalid(FieldErrors.One("file", "No.")), 400)
            .SetArgDisplayNames("invalid");
        yield return new TestCaseData(new LinkRedemption.TooLarge(), 413).SetArgDisplayNames("too large");
    }

    [TestCaseSource(nameof(Redemptions))]
    public void Should_AnswerTheOutcomesStatus_When_AFileWasSent(object redemption, int status) =>
        Assert.That(StatusOf(UploadLinkEndpoints.Answer((LinkRedemption)redemption)), Is.EqualTo(status));

    [Test]
    public void Should_Answer201_When_ALinkIsIssued() =>
        Assert.That(
            StatusOf(UploadLinkEndpoints.Answer(new TrackerGate<UploadLinkView>.Allowed(
                new UploadLinkView(DateTimeOffset.UnixEpoch, "https://tcms.example.com")))),
            Is.EqualTo(201));

    [Test]
    public void Should_Answer403_When_IssuingALinkIsDenied() =>
        Assert.That(StatusOf(UploadLinkEndpoints.Answer(new TrackerGate<UploadLinkView>.Denied())), Is.EqualTo(403));

    [Test]
    public void Should_Answer404_When_TheIssueToLinkIsUnreachable() =>
        Assert.That(StatusOf(UploadLinkEndpoints.Answer(new TrackerGate<UploadLinkView>.Unreachable())), Is.EqualTo(404));
}
