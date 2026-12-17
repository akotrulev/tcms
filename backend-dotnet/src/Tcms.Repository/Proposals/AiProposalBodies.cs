using System.Text.Json;
using Tcms.Http.Contract;
using Tcms.Repository.Cases;

namespace Tcms.Repository.Proposals;

/// <summary>
/// <c>POST …/ai-proposals</c>. The case is a <see cref="CaseRequest"/> read leniently and stored as sent: a proposal is a suggestion, and judging
/// it whole at filing would answer "is this a legal case" twice, a week apart, against a project that has moved. <c>verdict</c> is a claim and
/// never a source: a <c>verdictSource</c> member in the body is an undeclared one and is ignored.
/// </summary>
internal sealed record AiProposalBody(
    CaseRequest? TestCase, ProposalVerdict? Verdict, IReadOnlyList<ProposalClaimBody?>? Verifies, JsonElement? Grounding);

/// <summary>One claim on the way in, every member nullable so a missing page or block is a field error and not a bind failure.</summary>
internal sealed record ProposalClaimBody(Guid? PageId, Guid? BlockId, string? Relationship);

/// <summary>One claim as stored and as served, relationship exactly as the proposer spelled it (a consumer parses it, the queue shows it).</summary>
internal sealed record ProposalClaim(Guid PageId, Guid BlockId, string? Relationship);

/// <summary><c>POST …/reject</c>: the note is optional, because a mandatory reason on a queue of fifty is a form filled with the word no.</summary>
internal sealed record ProposalRejectionBody(string? Note);

internal sealed record AiProposalView(
    Guid Id,
    Guid ProjectId,
    Guid? SuiteId,
    string Title,
    System.Text.Json.Nodes.JsonNode? TestCase,
    string Verdict,
    string VerdictSource,
    IReadOnlyList<ProposalClaim> Verifies,
    System.Text.Json.Nodes.JsonNode? Grounding,
    string Status,
    DateTimeOffset CreatedAt,
    UserRef? CreatedBy,
    bool FiledByAgent,
    DateTimeOffset? DecidedAt,
    UserRef? DecidedBy,
    string? DecisionNote,
    AcceptedCaseView? AcceptedCase);

internal sealed record AcceptedCaseView(Guid Id, string Key);

internal sealed record AiProposalSummaryView(
    Guid Id,
    string Title,
    Guid? SuiteId,
    string Verdict,
    string VerdictSource,
    string Status,
    DateTimeOffset CreatedAt,
    UserRef? CreatedBy,
    bool FiledByAgent,
    int StepCount);

internal sealed record AiProposalPageView(IReadOnlyList<AiProposalSummaryView> Items, int Page, int Size, long Total);

/// <summary>
/// <c>repository.proposal_accepted</c>'s payload — the Java <c>ProposalAcceptedEvent</c>. The member names are a wire format the documentation
/// module reads in its own type (plan 025 D36): <c>ProposalAcceptedEventTests</c> pins them.
/// </summary>
internal sealed record ProposalAcceptedEvent(Guid ProposalId, Guid ProjectId, Guid CaseId, Guid AcceptedBy, IReadOnlyList<ProposalClaim> Verifies)
{
    public const string Aggregate = "ai_proposal";
}
