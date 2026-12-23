using System.Text.Json;
using Tcms.Http.Contract;
using Tcms.Repository.Cases;

namespace Tcms.Repository.Proposals;

/// <summary>
/// <c>POST …/ai-proposals</c>. The case is a <see cref="CaseRequest"/> read leniently and stored as sent: a proposal is a suggestion, and judging
/// it whole at filing would answer "is this a legal case" twice, a week apart, against a project that has moved. <c>verdict</c> is a claim and
/// never a source: a <c>verdictSource</c> member in the body is an undeclared one and is ignored.
/// <c>issueKey</c> names the issue of this project the case is proposed for, and <c>reason</c> says why (plan 047).
/// </summary>
public sealed record AiProposalBody(
    CaseRequest? TestCase,
    ProposalVerdict? Verdict,
    IReadOnlyList<ProposalClaimBody?>? Verifies,
    JsonElement? Grounding,
    string? IssueKey,
    string? Reason);

/// <summary>One claim on the way in, every member nullable so a missing page or block is a field error and not a bind failure.</summary>
public sealed record ProposalClaimBody(Guid? PageId, Guid? BlockId, string? Relationship);

/// <summary>One claim as stored and as served, relationship exactly as the proposer spelled it (a consumer parses it, the queue shows it).</summary>
public sealed record ProposalClaim(Guid PageId, Guid BlockId, string? Relationship);

/// <summary><c>POST …/reject</c>: the note is optional, because a mandatory reason on a queue of fifty is a form filled with the word no.</summary>
internal sealed record ProposalRejectionBody(string? Note);

/// <summary><c>POST …/accept</c>: absent, or a case a person edited, which is created in place of the filed one, whole (plan 047).</summary>
internal sealed record ProposalAcceptBody(CaseRequest? TestCase);

public sealed record AiProposalView(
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
    AcceptedCaseView? AcceptedCase,
    string? IssueKey,
    string? Reason);

public sealed record AcceptedCaseView(Guid Id, string Key);

public sealed record AiProposalSummaryView(
    Guid Id,
    string Title,
    Guid? SuiteId,
    string Verdict,
    string VerdictSource,
    string Status,
    DateTimeOffset CreatedAt,
    UserRef? CreatedBy,
    bool FiledByAgent,
    int StepCount,
    string? IssueKey,
    string? Reason);

public sealed record AiProposalPageView(IReadOnlyList<AiProposalSummaryView> Items, int Page, int Size, long Total);

/// <summary>
/// <c>repository.proposal_accepted</c>'s payload — the Java <c>ProposalAcceptedEvent</c>. The member names are a wire format the documentation
/// module reads in its own type (plan 025 D36): <c>ProposalAcceptedEventTests</c> pins them. <c>IssueId</c> is the issue the
/// case was proposed for, which the tracker module links it to (plan 047), or null.
/// </summary>
internal sealed record ProposalAcceptedEvent(
    Guid ProposalId, Guid ProjectId, Guid CaseId, Guid AcceptedBy, IReadOnlyList<ProposalClaim> Verifies, Guid? IssueId)
{
    public const string Aggregate = "ai_proposal";
}
