namespace Tcms.Provisioning;

/// <summary>What <see cref="ExportBlobs.WriteAsync"/> archived, per root label, and the rows whose bytes were gone.</summary>
internal sealed record ExportedBlobs(
    IReadOnlyDictionary<string, ExportManifest.BlobSummary> Roots, IReadOnlyList<ExportManifest.MissingBlob> Missing);
