using Tcms.Storage;

namespace Tcms.Documentation;

/// <summary>A stored file on its way out: what to call it, what to say it is, and its bytes, which the response disposes.</summary>
internal sealed record FileDownload(string Filename, string ContentType, StoredBlob Blob);
