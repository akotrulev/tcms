using Tcms.Storage;

namespace Tcms.Reporting;

/// <summary>A stored report on its way out. The caller disposes <see cref="Blob"/>.</summary>
internal sealed record ReportDownload(string Filename, string ContentType, StoredBlob Blob);
