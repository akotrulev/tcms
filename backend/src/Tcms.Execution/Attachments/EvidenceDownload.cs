using Tcms.Storage;

namespace Tcms.Execution.Attachments;

/// <summary>The bytes of one piece of evidence and what the response headers say about them. The response disposes the blob.</summary>
internal sealed record EvidenceDownload(string Filename, string ContentType, StoredBlob Blob);
