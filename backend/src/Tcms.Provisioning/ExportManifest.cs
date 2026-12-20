using System.Text.Json;

namespace Tcms.Provisioning;

/// <summary>
/// <c>manifest.json</c> — what the archive says about itself, in the Java <c>ExportManifest</c>'s shape. Written last, so a
/// killed process cannot leave an archive that carries one.
/// </summary>
/// <param name="FormatVersion">This document's shape; an importer refuses one it does not know.</param>
/// <param name="ExportedAt">When the walk ran, ISO-8601 UTC to the second.</param>
/// <param name="SchemaVersion">The head migration's number: the first thing an importer must check.</param>
/// <param name="LogoBlob">What became of <c>company.logo_storage_key</c>, which nothing in this build writes.</param>
/// <param name="Complete">Whether every row's bytes were found: exit 3's machine-readable form.</param>
internal sealed record ExportManifest(
    int FormatVersion,
    string ExportedAt,
    string SchemaVersion,
    ExportManifest.CompanyRef Company,
    IReadOnlyList<ExportManifest.TableEntry> Tables,
    IReadOnlyList<ExportManifest.ExcludedTable> ExcludedTables,
    IReadOnlyDictionary<string, ExportManifest.BlobSummary> Blobs,
    IReadOnlyList<ExportManifest.MissingBlob> MissingBlobs,
    IReadOnlyList<ExportManifest.OrphanBlob> OrphanBlobs,
    IReadOnlyDictionary<string, long> Sentinels,
    string LogoBlob,
    bool Complete)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public byte[] ToJson() => JsonSerializer.SerializeToUtf8Bytes(this, Options);

    public sealed record CompanyRef(string Id, string Slug, string DisplayName, string Status);

    /// <param name="Sha256">Of the entry's bytes, so a truncated or edited archive is detectable months later.</param>
    public sealed record TableEntry(string Name, long Rows, string Sha256, IReadOnlyList<string> RedactedColumns);

    /// <param name="Reason">One of <see cref="ExportExclusion"/>.</param>
    public sealed record ExcludedTable(string Name, string Reason);

    public sealed record BlobSummary(int Files, long Bytes);

    /// <summary>A walked row naming bytes that are not on disk.</summary>
    public sealed record MissingBlob(string Table, string Id, string StorageKey);

    /// <summary>A file under the company's prefix that no exported row names: listed, never archived.</summary>
    public sealed record OrphanBlob(string Root, string Path);
}
