using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>The manifest's <c>company</c>: the four fields a reader identifies it by.</summary>
public sealed record ExportCompanyRefDto
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("slug")]
    public string Slug { get; init; } = string.Empty;

    [JsonPropertyName("displayName")]
    public string DisplayName { get; init; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; init; } = string.Empty;
}
