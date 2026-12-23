using Tcms.Http.Contract;
using Tcms.Tracker.Refinement;

namespace Tcms.Tracker.Persistence;

/// <summary>The writers of <see cref="RefinementItem"/>.</summary>
public sealed partial class RefinementItem
{
    /// <summary>A new item of a round, waiting for a person.</summary>
    internal static RefinementItem Propose(
        Guid id,
        Guid companyId,
        Guid proposalId,
        Guid issueId,
        RefinementItemKind kind,
        int position,
        string title,
        string? description,
        Guid? typeId,
        Guid? stackId,
        string criteria,
        string needs) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProposalId = proposalId,
            IssueId = issueId,
            Kind = kind.ToString(),
            Position = position,
            Title = title,
            Description = description,
            TypeId = typeId,
            StackId = stackId,
            Criteria = criteria,
            Needs = needs,
            Status = nameof(RefinementItemStatus.PENDING),
        };

    /// <summary>A person took it. What was proposed stays, but for the needs: a later accept of their other end reads them.</summary>
    /// <param name="createdIssueId">The issue it became; null for a criterion.</param>
    /// <param name="needs">The needs the person kept.</param>
    /// <param name="edited">Whether they changed any of it.</param>
    /// <exception cref="InvalidOperationException">The item no longer waits.</exception>
    internal void Accept(Guid userId, DateTimeOffset now, Guid? createdIssueId, string needs, bool edited)
    {
        if (Status != nameof(RefinementItemStatus.PENDING))
        {
            throw new InvalidOperationException($"Refinement item {Id} is {Status} and cannot be accepted.");
        }

        Status = nameof(RefinementItemStatus.ACCEPTED);
        DecidedAt = now.UtcDateTime;
        DecidedBy = userId;
        CreatedIssueId = createdIssueId;
        Needs = needs;
        Edited = edited;
    }
}
