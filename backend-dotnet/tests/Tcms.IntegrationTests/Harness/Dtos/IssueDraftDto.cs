using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>The three fields of <c>IssueInput</c> the Java assistant tests sent: an unassigned issue of a type, titled.</summary>
public sealed record IssueDraftDto
{
    [JsonPropertyName("projectId")]
    public Guid ProjectId { get; init; }

    [JsonPropertyName("typeId")]
    public Guid TypeId { get; init; }

    [JsonPropertyName("title")]
    public string Title { get; init; } = string.Empty;
}
