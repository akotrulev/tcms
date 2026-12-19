using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>How much of one blob root travelled.</summary>
public sealed record ExportBlobSummaryDto
{
    [JsonPropertyName("files")]
    public int Files { get; init; }

    [JsonPropertyName("bytes")]
    public long Bytes { get; init; }
}
