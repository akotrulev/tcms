namespace Tcms.Repository.Persistence;

/// <summary>
/// The Java <c>AiProposal</c>: written once, then decided once. Everything but <c>status</c> and the four decision columns is fixed at
/// filing, so a reviewer reads what the agent said and not what it was later edited to say.
/// </summary>
public sealed partial class AiProposal
{
    public const string Pending = "PENDING";
    public const string Accepted = "ACCEPTED";
    public const string Rejected = "REJECTED";
    public const string Unverified = "UNVERIFIED";

    /// <summary>What a caller who asserted nothing is recorded as.</summary>
    public const string SourceNone = "NONE";

    /// <summary>What a caller who asserted anything — <c>UNVERIFIED</c> included — is recorded as. <c>TCMS_VERIFIED</c> is unreachable from here and from V43's CHECK.</summary>
    public const string SourceExternal = "EXTERNAL";

    /// <param name="claimedVerdict">The verdict as sent, or null; the source is derived from whether one was sent, never taken from the caller.</param>
    internal static AiProposal File(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid? suiteId,
        string payload,
        string title,
        string? claimedVerdict,
        string? grounding,
        string? verifies,
        Guid authorId,
        Guid? tokenId,
        string? idempotencyKey,
        Guid? issueId,
        string? reason,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            SuiteId = suiteId,
            Payload = payload,
            Title = title,
            Verdict = claimedVerdict ?? Unverified,
            VerdictSource = claimedVerdict is null ? SourceNone : SourceExternal,
            Grounding = grounding,
            Verifies = verifies,
            Status = Pending,
            CreatedAt = now.UtcDateTime,
            CreatedBy = authorId,
            CreatedTokenId = tokenId,
            CreatedIdempotencyKey = idempotencyKey,
            IssueId = issueId,
            Reason = reason,
        };

    internal void Accept(Guid caseId, Guid deciderId, DateTimeOffset now)
    {
        Status = Accepted;
        AcceptedCaseId = caseId;
        DecidedBy = deciderId;
        DecidedAt = now.UtcDateTime;
    }

    internal void Reject(Guid deciderId, string? note, DateTimeOffset now)
    {
        Status = Rejected;
        DecisionNote = note;
        DecidedBy = deciderId;
        DecidedAt = now.UtcDateTime;
    }
}
