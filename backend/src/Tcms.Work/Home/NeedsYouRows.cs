namespace Tcms.Work.Home;

/// <summary>A listed issue of a cut release whose newest verdict there is a failure.</summary>
/// <param name="Retest">True once the issue entered a done status after that verdict.</param>
internal sealed record FailedIssueRow(
    Guid ProjectId,
    Guid ReleaseId,
    string IssueKey,
    string Text,
    Guid? AssigneeId,
    Guid? PartOwnerId,
    bool Retest,
    DateTimeOffset JudgedAt,
    DateTimeOffset StatusEnteredAt);

/// <summary>An area or part of a cut release with issues still to test or to re-test, and nobody to do it.</summary>
internal sealed record UnownedPartRow(
    Guid ProjectId, Guid ReleaseId, string StackName, string Version, string? AreaName, int Part, DateTimeOffset CutAt);

/// <summary>A release in production that its close would refuse.</summary>
internal sealed record BlockedCloseRow(
    Guid ProjectId, Guid ReleaseId, string StackName, string Version, DateTimeOffset ProductionAt);

/// <summary>One issue a finished run held for a person, and which nothing has answered since.</summary>
internal sealed record RunCheckRow(
    Guid ProjectId,
    Guid ReleaseId,
    Guid RunId,
    string IssueKey,
    string Text,
    Guid? PartOwnerId,
    Guid StartedBy,
    DateTimeOffset FinishedAt);

/// <summary>A finished run with assumptions nobody has confirmed, and how many.</summary>
internal sealed record RunAssumptionsRow(
    Guid ProjectId,
    Guid ReleaseId,
    Guid RunId,
    string StackName,
    string Version,
    string? AreaName,
    int Part,
    Guid? PartOwnerId,
    Guid StartedBy,
    DateTimeOffset FinishedAt,
    int Unconfirmed);

/// <summary>A finding nobody has logged or closed.</summary>
internal sealed record OpenFindingRow(
    Guid ProjectId, Guid ReleaseId, Guid FindingId, string Kind, string Title, Guid? OwnerId, DateTimeOffset CreatedAt);

/// <summary>An issue marked blocked.</summary>
internal sealed record BlockedIssueRow(Guid ProjectId, string IssueKey, string Text, Guid? AssigneeId, DateTimeOffset BlockedAt);

/// <summary>An issue whose merged pull request could not finish it.</summary>
/// <param name="Since">When the history last said so.</param>
internal sealed record WaitingMergeRow(
    Guid ProjectId, string IssueKey, string Text, Guid? AssigneeId, string Reason, DateTimeOffset Since);

/// <summary>A name AI proposed as a new area, on one or more issues of a project.</summary>
internal sealed record ProposedAreaRow(Guid ProjectId, string Name, DateTimeOffset Since);

/// <summary>An issue whose latest refinement round still waits on a person.</summary>
/// <param name="FiledBy">Who filed that round.</param>
internal sealed record RefinementRow(
    Guid ProjectId, string IssueKey, string Text, Guid FiledBy, bool ByServerAgent, DateTimeOffset Since);

/// <summary>An issue with suggested or proposed cases nobody has decided.</summary>
/// <param name="InCutRelease">Whether a cut release lists the issue for testing, on its own or under its parent.</param>
internal sealed record CaseReviewRow(
    Guid ProjectId,
    string IssueKey,
    string Text,
    Guid? AssigneeId,
    bool InCutRelease,
    Guid? PartOwnerId,
    DateTimeOffset Since);

/// <summary>A project's waiting proposals that name no issue.</summary>
/// <param name="Title">The oldest one's.</param>
internal sealed record CaseProposalsRow(Guid ProjectId, string Title, int Waiting, DateTimeOffset Since);

/// <summary>
/// A project's AI jobs that have not started: those its server agent may run, or those only the reader's page can, with what
/// that server agent stands at.
/// </summary>
/// <param name="Title">The oldest job's.</param>
/// <param name="AgentEnabled">Null when the project has no server agent; its other three columns then say nothing.</param>
internal sealed record PendingAiJobsRow(
    Guid ProjectId,
    bool Unattended,
    string Title,
    int Jobs,
    DateTimeOffset Since,
    bool? AgentEnabled,
    bool? KeyRefused,
    long? TokensThisMonth,
    long? MonthlyTokenBudget)
{
    public ServerAgentStanding? Agent =>
        this is { AgentEnabled: { } enabled, KeyRefused: { } refused, TokensThisMonth: { } spent, MonthlyTokenBudget: { } budget }
            ? new ServerAgentStanding(enabled, refused, spent, budget)
            : null;
}

/// <summary>What decides whether a project's server agent would start a job now.</summary>
internal sealed record ServerAgentStanding(bool Enabled, bool KeyRefused, long TokensThisMonth, long MonthlyTokenBudget);

/// <summary>An AI job that failed.</summary>
internal sealed record FailedAiJobRow(Guid ProjectId, Guid? RequestedBy, string Title, DateTimeOffset FailedAt);
