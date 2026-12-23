using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>The case a proposal holds, as filed.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
public sealed record IssueProposalCaseDto
{
    [JsonPropertyName("title")]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("steps")]
    public IReadOnlyList<IssueProposalStepDto> Steps { get; init; } = [];
}
