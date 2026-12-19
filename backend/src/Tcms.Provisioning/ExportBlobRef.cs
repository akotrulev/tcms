using Tcms.Storage;

namespace Tcms.Provisioning;

/// <summary>One row's claim on some bytes: the root they live under, the table and row that say so, and the key.</summary>
internal sealed record ExportBlobRef(StorageRoot Root, string Table, string RowId, string Key);
