using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>A walked row naming bytes that are not on disk.</summary>
public sealed record ExportMissingBlobDto
{
    [JsonPropertyName("table")]
    public string Table { get; init; } = string.Empty;

    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("storageKey")]
    public string StorageKey { get; init; } = string.Empty;
}
