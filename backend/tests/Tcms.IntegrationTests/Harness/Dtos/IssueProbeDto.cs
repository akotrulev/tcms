using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>The four fields of <c>IssueInput</c> the Java assignment probe sent, and nothing else.</summary>
public sealed record IssueProbeDto
{
    [JsonPropertyName("projectId")]
    public Guid ProjectId { get; init; }

    [JsonPropertyName("typeId")]
    public Guid TypeId { get; init; }

    [JsonPropertyName("title")]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("assigneeId")]
    public Guid AssigneeId { get; init; }
}
