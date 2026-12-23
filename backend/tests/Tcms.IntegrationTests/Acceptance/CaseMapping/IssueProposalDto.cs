using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>A served proposal, for the members these tests assert on: the harness's own DTO reads neither <c>issueKey</c> nor <c>reason</c>.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
public sealed record IssueProposalDto
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("issueKey")]
    public string? IssueKey { get; init; }

    [JsonPropertyName("reason")]
    public string? Reason { get; init; }

    [JsonPropertyName("status")]
    public string Status { get; init; } = string.Empty;

    [JsonPropertyName("testCase")]
    public IssueProposalCaseDto TestCase { get; init; } = new();
}
