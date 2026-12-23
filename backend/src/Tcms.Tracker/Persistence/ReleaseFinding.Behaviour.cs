using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Findings;

namespace Tcms.Tracker.Persistence;

/// <summary>
/// A finding is recorded <c>OPEN</c> and owned by its recorder (plan 046). Every change of the report, the owner or a ruling
/// raises <see cref="RowVersion"/>, which a writer compares under the row's lock.
/// </summary>
public sealed partial class ReleaseFinding
{
    internal static ReleaseFinding Record(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid releaseId,
        Guid runId,
        int number,
        Guid userId,
        bool byToken,
        string? idempotencyKey,
        DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            ReleaseId = releaseId,
            RunId = runId,
            Number = number,
            Kind = nameof(FindingKind.BUG),
            Severity = nameof(Priority.MEDIUM),
            Title = string.Empty,
            Status = nameof(FindingStatus.OPEN),
            OwnerId = userId,
            RowVersion = 1,
            CreatedAt = now.UtcDateTime,
            CreatedBy = userId,
            UpdatedAt = now.UtcDateTime,
            ByToken = byToken,
            CreatedIdempotencyKey = idempotencyKey,
        };

    /// <summary>Replaces the whole report: what <paramref name="report"/> leaves out is cleared, except the severity.</summary>
    internal void Write(FindingContent report, Guid? foundInIssueId, Guid? sameAsIssueId)
    {
        Title = report.Title;
        Kind = report.Kind.ToString();
        Severity = report.Severity?.ToString() ?? Severity;
        Steps = report.Steps;
        Expected = report.Expected;
        DecidedBy = report.DecidedBy;
        Actual = report.Actual;
        Environment = report.Environment;
        Build = report.Build;
        Account = report.Account;
        NoFileReason = report.NoFileReason;
        TestId = report.TestId;
        StillFails = report.StillFails;
        StackId = report.StackId;
        FoundInIssueId = foundInIssueId;
        SameAsIssueId = sameAsIssueId;
    }

    /// <summary>A person turned the question into a bug.</summary>
    internal void Rule(Guid userId, DateTimeOffset now)
    {
        RuledBy = userId;
        RuledAt = now.UtcDateTime;
    }

    /// <summary>A question again: no ruling of it stands.</summary>
    internal void Unrule()
    {
        RuledBy = null;
        RuledAt = null;
    }

    internal void Assign(Guid? ownerId) => OwnerId = ownerId;

    /// <summary>A person checked it and said what it becomes: <paramref name="issueId"/> is what it became or joined.</summary>
    internal void Log(FindingOutcome outcome, Guid issueId, Guid userId, DateTimeOffset now)
    {
        Status = nameof(FindingStatus.LOGGED);
        Outcome = outcome.ToString();
        IssueId = issueId;
        VerifiedBy = userId;
        VerifiedAt = now.UtcDateTime;
        Changed(now);
    }

    internal void Close(FindingCloseReason reason, string? note, Guid? duplicateOfId, Guid userId, DateTimeOffset now)
    {
        Status = nameof(FindingStatus.CLOSED);
        CloseReason = reason.ToString();
        CloseNote = note;
        DuplicateOfId = duplicateOfId;
        ClosedBy = userId;
        ClosedAt = now.UtcDateTime;
        Changed(now);
    }

    /// <summary>Open again: what logging or closing set is cleared, and what either wrote elsewhere stays.</summary>
    internal void Reopen(DateTimeOffset now)
    {
        Status = nameof(FindingStatus.OPEN);
        Outcome = null;
        IssueId = null;
        VerifiedBy = null;
        VerifiedAt = null;
        CloseReason = null;
        CloseNote = null;
        DuplicateOfId = null;
        ClosedBy = null;
        ClosedAt = null;
        Changed(now);
    }

    internal void Changed(DateTimeOffset now)
    {
        RowVersion++;
        UpdatedAt = now.UtcDateTime;
    }
}
