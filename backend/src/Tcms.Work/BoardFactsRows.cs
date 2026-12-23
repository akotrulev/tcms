namespace Tcms.Work;

/// <summary>An issue still open: the one row-backed card. An epic's status is already derived from its stories.</summary>
internal sealed record AssignedIssue(
    Guid IssueId,
    Guid ProjectId,
    string IssueKey,
    string Title,
    string? Description,
    string TypeLevel,
    Guid StatusId,
    string StatusName,
    string StatusKind,
    string? Priority,
    DateOnly? DueDate,
    Guid? AssigneeId);

/// <summary>One move the workflow allows out of <see cref="FromStatusId"/>.</summary>
internal sealed record LegalMove(Guid FromStatusId, Guid ToStatusId, string ToName, string ToKind, int ToPosition, string? ToRole);

/// <summary>An unrecorded execution in a live run; nobody need have taken it.</summary>
internal sealed record AssignedExecution(
    Guid ExecutionId, Guid ProjectId, string CaseKey, string CaseTitle, string RunName, Guid? AssigneeId);

/// <summary>
/// A review request one person has not answered. <see cref="RequestedBy"/> is null when the asker is gone.
/// </summary>
internal sealed record PendingReview(
    Guid ReviewId,
    Guid ProjectId,
    string SubjectType,
    Guid SubjectId,
    string SubjectKey,
    string SubjectTitle,
    Guid ReviewerId,
    Guid? RequestedBy,
    DateTimeOffset AskedAt);

/// <summary>A case carrying at least one health signal, and which.</summary>
internal sealed record FlaggedCase(Guid CaseId, Guid ProjectId, string CaseKey, string CaseTitle, Guid? OwnerId, string[] Signals);

/// <summary>A case somebody has quarantined: <see cref="OwnerId"/> owes the fix, <see cref="QuarantinedBy"/> decided.</summary>
internal sealed record QuarantinedCase(
    Guid CaseId, Guid ProjectId, string CaseKey, string CaseTitle, Guid? OwnerId, Guid? QuarantinedBy, string Reason);
