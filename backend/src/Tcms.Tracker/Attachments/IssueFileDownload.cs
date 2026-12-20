using Tcms.Storage;

namespace Tcms.Tracker.Attachments;

/// <summary>A file on its way out. <b>Whoever serves it disposes the blob.</b></summary>
internal sealed record IssueFileDownload(string Filename, string ContentType, StoredBlob Blob);
