namespace Tcms.Tracker.Persistence;

/// <summary>The one writer of <see cref="RefinementProposal"/>: a row is added and never edited.</summary>
public sealed partial class RefinementProposal
{
    internal static RefinementProposal File(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid issueId,
        int round,
        string? summary,
        string questions,
        Guid userId,
        Guid? tokenId,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            IssueId = issueId,
            Round = round,
            Summary = summary,
            Questions = questions,
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
            CreatedTokenId = tokenId,
        };
}
