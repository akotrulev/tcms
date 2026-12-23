namespace Tcms.Tracker.Releases.Cases;

/// <summary>
/// <c>repository.proposal_accepted</c> as this module reads it: the case a proposal became and the issue it was proposed for,
/// null for none. Its producer is <c>Tcms.Repository</c>; only a JSON document crosses (plan 025 D36).
/// </summary>
internal sealed record ProposedCaseAccepted(Guid ProposalId, Guid ProjectId, Guid CaseId, Guid? IssueId);
