namespace Tcms.Documentation.Links;

/// <summary>
/// <c>repository.proposal_accepted</c> as this module reads it — the consumer half of the pair whose producer is
/// <c>Tcms.Repository</c>'s <c>ProposalAcceptedEvent</c>. Two records on purpose: only a JSON document crosses (plan 025 D36).
/// </summary>
/// <param name="AcceptedBy">The person who accepted, and the links' author.</param>
internal sealed record ProposalAcceptedPayload(
    Guid ProposalId, Guid ProjectId, Guid CaseId, Guid AcceptedBy, IReadOnlyList<ProposalAcceptedTarget> Verifies);

/// <summary>One claimed statement; a null <paramref name="Relationship"/> is <c>VERIFIES</c>.</summary>
internal sealed record ProposalAcceptedTarget(Guid PageId, Guid BlockId, string? Relationship);
