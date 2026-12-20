using System.Text.Json.Serialization;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>
/// A served proposal for the members the proposal tests assert on (plan 027 Q6). The generated <c>AiProposal</c> carries the case as a whole <c>TestCaseInput</c>,
/// whose required enums cannot read the fragment a proposal is allowed to hold (it is stored unvalidated); the case here names the members the tests look at and
/// skips the rest, and the grounding is the document the agent sent, whose members the product does not interpret.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
public sealed record AiProposalDto
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("title")]
    public string Title { get; init; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; init; } = string.Empty;

    [JsonPropertyName("verdict")]
    public string Verdict { get; init; } = string.Empty;

    [JsonPropertyName("verdictSource")]
    public string VerdictSource { get; init; } = string.Empty;

    [JsonPropertyName("filedByAgent")]
    public bool FiledByAgent { get; init; }

    [JsonPropertyName("decisionNote")]
    public string? DecisionNote { get; init; }

    [JsonPropertyName("decidedBy")]
    public UserRef? DecidedBy { get; init; }

    [JsonPropertyName("acceptedCase")]
    public AcceptedCase? AcceptedCase { get; init; }

    [JsonPropertyName("testCase")]
    public ProposedCaseDto TestCase { get; init; } = new();

    [JsonPropertyName("verifies")]
    public IReadOnlyList<ProposedClaimDto> Verifies { get; init; } = [];

    [JsonPropertyName("grounding")]
    public ProposalGroundingDto? Grounding { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
public sealed record ProposedCaseDto
{
    [JsonPropertyName("objective")]
    public string? Objective { get; init; }

    [JsonPropertyName("steps")]
    public IReadOnlyList<DraftStepDto> Steps { get; init; } = [];
}

/// <summary>One requirement a proposal claims to verify, as filed: the relationship stays null until the link is written.</summary>
public sealed record ProposedClaimDto
{
    [JsonPropertyName("pageId")]
    public Guid PageId { get; init; }

    [JsonPropertyName("blockId")]
    public Guid BlockId { get; init; }

    [JsonPropertyName("relationship")]
    public string? Relationship { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
public sealed record ProposalGroundingDto
{
    [JsonPropertyName("note")]
    public string? Note { get; init; }

    [JsonPropertyName("unverified_claims")]
    public IReadOnlyList<string> UnverifiedClaims { get; init; } = [];

    [JsonPropertyName("steps")]
    public IReadOnlyList<GroundingStepDto> Steps { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
public sealed record GroundingStepDto
{
    [JsonPropertyName("rejected")]
    public string? Rejected { get; init; }
}

/// <summary>A page of the review queue: <c>PageMeta</c> and the summary rows, which carry no case.</summary>
public sealed record AiProposalPageDto
{
    [JsonPropertyName("page")]
    public int Page { get; init; }

    [JsonPropertyName("size")]
    public int Size { get; init; }

    [JsonPropertyName("total")]
    public int Total { get; init; }

    [JsonPropertyName("items")]
    public IReadOnlyList<AiProposalSummary> Items { get; init; } = [];
}
