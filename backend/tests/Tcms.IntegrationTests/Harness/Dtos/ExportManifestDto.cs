using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>
/// <c>manifest.json</c> as the Java <c>ExportManifest</c> writes it (plan 026 B9: the same layout). Read with unmapped
/// members disallowed, so a field the Java does not write fails the read.
/// </summary>
public sealed record ExportManifestDto
{
    [JsonPropertyName("formatVersion")]
    public int FormatVersion { get; init; }

    [JsonPropertyName("exportedAt")]
    public DateTimeOffset ExportedAt { get; init; }

    [JsonPropertyName("schemaVersion")]
    public string SchemaVersion { get; init; } = string.Empty;

    [JsonPropertyName("company")]
    public ExportCompanyRefDto Company { get; init; } = new();

    [JsonPropertyName("tables")]
    public IReadOnlyList<ExportTableEntryDto> Tables { get; init; } = [];

    [JsonPropertyName("excludedTables")]
    public IReadOnlyList<ExportExcludedTableDto> ExcludedTables { get; init; } = [];

    [JsonPropertyName("blobs")]
    public IReadOnlyDictionary<string, ExportBlobSummaryDto> Blobs { get; init; } = new Dictionary<string, ExportBlobSummaryDto>();

    [JsonPropertyName("missingBlobs")]
    public IReadOnlyList<ExportMissingBlobDto> MissingBlobs { get; init; } = [];

    [JsonPropertyName("orphanBlobs")]
    public IReadOnlyList<ExportOrphanBlobDto> OrphanBlobs { get; init; } = [];

    [JsonPropertyName("sentinels")]
    public IReadOnlyDictionary<string, long> Sentinels { get; init; } = new Dictionary<string, long>();

    [JsonPropertyName("logoBlob")]
    public string LogoBlob { get; init; } = string.Empty;

    [JsonPropertyName("complete")]
    public bool Complete { get; init; }
}
