using Tcms.Repository.Attachments;
using Tcms.Storage;
using AttachmentEntity = Tcms.Storage.Persistence.Attachment;

namespace Tcms.Repository.UnitTests.Attachments;

[TestFixture]
public sealed class AttachmentViewsTests
{
    [Test]
    public void Should_BuildTheDownloadUrlOnTheServer()
    {
        var project = Guid.Parse("0193f000-0000-7000-8000-00000000f601");
        var caseId = Guid.Parse("0193f000-0000-7000-8000-00000000f602");
        var file = AttachmentEntity.ForCase(
            Guid.Parse("0193f000-0000-7000-8000-00000000f603"), Guid.Parse("0193f000-0000-7000-8000-00000000f604"), project, caseId, "key",
            new BlobUpload("shot.png", "image/png", 3, Stream.Null), new BlobFacts(3, "checksum"), Guid.Parse("0193f000-0000-7000-8000-00000000f605"), DateTimeOffset.UnixEpoch);

        var view = AttachmentViews.Of(file, project, caseId, null);

        Assert.That(view.Url, Is.EqualTo($"/api/v1/projects/{project:D}/cases/{caseId:D}/attachments/{file.Id:D}/content"));
    }
}
