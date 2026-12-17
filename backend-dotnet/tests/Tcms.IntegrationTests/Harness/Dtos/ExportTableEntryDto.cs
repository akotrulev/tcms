using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>One walked table: its row count, the sha256 of its <c>tables/&lt;name&gt;.jsonl</c> entry and the columns dropped from it.</summary>
public sealed record ExportTableEntryDto
{
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("rows")]
    public long Rows { get; init; }

    [JsonPropertyName("sha256")]
    public string Sha256 { get; init; } = string.Empty;

    [JsonPropertyName("redactedColumns")]
    public IReadOnlyList<string> RedactedColumns { get; init; } = [];
}
