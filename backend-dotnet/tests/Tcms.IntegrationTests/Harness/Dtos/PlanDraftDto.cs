using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>The three fields of <c>TestPlanInput</c> the Java review tests sent: a named plan with an empty scope.</summary>
public sealed record PlanDraftDto
{
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("suiteIds")]
    public IReadOnlyList<Guid> SuiteIds { get; init; } = [];

    [JsonPropertyName("caseIds")]
    public IReadOnlyList<Guid> CaseIds { get; init; } = [];
}
