namespace Tcms.Tracker.Persistence;

/// <summary>The statuses of a suggestion and its two writes: filed once, decided once.</summary>
public sealed partial class IssueCaseSuggestion
{
    internal const string Pending = "PENDING";
    internal const string Accepted = "ACCEPTED";
    internal const string Rejected = "REJECTED";

    /// <summary>A waiting suggestion. <c>case_id</c> has no foreign key: the caller checks the case exists.</summary>
    /// <param name="userId">Who filed it: the owner of the token when one did.</param>
    internal static IssueCaseSuggestion Suggest(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid issueId,
        Guid caseId,
        string reason,
        Guid userId,
        Guid? tokenId,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            IssueId = issueId,
            CaseId = caseId,
            Reason = reason,
            Status = Pending,
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
            CreatedTokenId = tokenId,
        };

    /// <summary>A person's answer to a waiting suggestion.</summary>
    /// <exception cref="InvalidOperationException">It was already decided.</exception>
    internal void Decide(bool accept, Guid userId, DateTimeOffset now)
    {
        if (Status != Pending)
        {
            throw new InvalidOperationException($"Suggestion {Id} is already {Status}.");
        }

        Status = accept ? Accepted : Rejected;
        DecidedAt = now.UtcDateTime;
        DecidedBy = userId;
    }
}
