using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
public sealed record IssueProposalStepDto
{
    [JsonPropertyName("action")]
    public string? Action { get; init; }
}
