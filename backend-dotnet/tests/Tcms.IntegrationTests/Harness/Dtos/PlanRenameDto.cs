using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>A <c>TestPlanUpdateInput</c> naming the plan and nothing else — the Java review tests' edit.</summary>
public sealed record PlanRenameDto
{
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;
}
