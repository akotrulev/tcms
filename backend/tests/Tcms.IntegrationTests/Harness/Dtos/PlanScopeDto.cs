using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>
/// A <c>TestPlanUpdateInput</c> carrying the plan's name back unchanged and a new suite scope: a PATCH omitting a scalar
/// clears it, and a scope change is what writes a new plan version.
/// </summary>
public sealed record PlanScopeDto
{
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("suiteIds")]
    public IReadOnlyList<Guid> SuiteIds { get; init; } = [];
}
