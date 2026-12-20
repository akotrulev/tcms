using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using AttachmentEntity = Tcms.Storage.Persistence.Attachment;

namespace Tcms.Repository.Attachments;

/// <summary>The one rendering of a case's file, shared by the case detail and the upload's answer so the two cannot disagree about a field.</summary>
internal static class AttachmentViews
{
    /// <summary>
    /// <c>url</c> is built here rather than by the SPA: a client that composes the path is a second place the route is spelled, and a route
    /// change would then break a download with a 404 that looks like a missing file.
    /// </summary>
    public static Attachment Of(AttachmentEntity file, Guid projectId, Guid caseId, UserRef? uploader) =>
        new(
            commentId: null,
            contentType: file.ContentType,
            filename: file.Filename,
            id: file.Id,
            sizeBytes: file.SizeBytes,
            uploadedAt: Wire.Instant(file.CreatedAt),
            uploadedBy: uploader,
            url: $"/api/v1/projects/{projectId:D}/cases/{caseId:D}/attachments/{file.Id:D}/content");
}
