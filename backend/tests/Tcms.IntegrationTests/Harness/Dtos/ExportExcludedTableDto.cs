using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>A table left out of the archive, and why (<c>INSTANCE_REFERENCE</c>, <c>CREDENTIAL_ONLY</c>, …).</summary>
public sealed record ExportExcludedTableDto
{
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("reason")]
    public string Reason { get; init; } = string.Empty;
}
