namespace Tcms.Work.Home;

/// <summary>An issue in the Working or In review role.</summary>
/// <param name="Total">How many there are, those past the limit included.</param>
internal sealed record ProgressIssueRow(
    Guid ProjectId,
    string IssueKey,
    string Title,
    string? Summary,
    Guid? AssigneeId,
    bool Blocked,
    string Role,
    int Total);

/// <summary>A release that is cut and not closed, with its issues for testing counted.</summary>
internal sealed record ProgressReleaseRow(
    Guid ReleaseId,
    Guid ProjectId,
    string StackName,
    string Version,
    bool InProduction,
    int Passed,
    int Failed,
    int ToTest);

/// <summary>A runbook run that is running.</summary>
internal sealed record ProgressRunRow(
    Guid RunId, Guid ReleaseId, Guid ProjectId, string? AreaName, int Part, Guid StartedBy, DateTimeOffset StartedAt);

/// <summary>
/// One finished piece of work. A finished issue carries no actor: its history says who. Every other kind carries the actor of
/// its history row, else the user its own row names.
/// </summary>
/// <param name="Title">Empty for a release and a runbook run, which are named by their stack and version.</param>
/// <param name="Total">How much was done in the period, what is past the limit included.</param>
internal sealed record DoneRow(
    string Kind,
    Guid ProjectId,
    DateTimeOffset At,
    string Title,
    string? StackName,
    string? Version,
    string? AreaName,
    int? Part,
    Guid? IssueId,
    string? IssueKey,
    Guid? ReleaseId,
    Guid? RunId,
    Guid? TestRunId,
    Guid? FindingId,
    int Total,
    Guid? UserId,
    Guid? TokenId,
    string? UserKind,
    string? TokenPurpose,
    Guid? TokenRoleId)
{
    public ChangeActor ToActor() => new(UserId, TokenId, UserKind, TokenPurpose, TokenRoleId);
}

/// <summary>One history row of one issue, with what its user and token are.</summary>
internal sealed record IssueAuditRow(
    Guid IssueId,
    DateTimeOffset OccurredAt,
    string Action,
    Guid? UserId,
    Guid? TokenId,
    string? UserKind,
    string? TokenPurpose,
    Guid? TokenRoleId)
{
    public ChangeActor ToActor() => new(UserId, TokenId, UserKind, TokenPurpose, TokenRoleId);
}

/// <summary>The finished AI jobs of one kind in one project.</summary>
internal sealed record AiWorkRow(Guid ProjectId, string JobKind, int Jobs);
