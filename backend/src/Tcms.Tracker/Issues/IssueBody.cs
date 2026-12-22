using Tcms.Http.Contract;

namespace Tcms.Tracker.Issues;

/// <summary>
/// <c>POST /issues</c>' <c>IssueInput</c>, with every member nullable so an absent one is named in a field error and not
/// defaulted. No key: it is the server's.
/// </summary>
public sealed record IssueBody(
    Guid? ProjectId,
    Guid? TypeId,
    string? Title,
    string? Description,
    string? ParentKey,
    Guid? AssigneeId,
    Priority? Priority,
    double? EstimateHours,
    DateOnly? StartDate,
    DateOnly? TargetDate,
    DateOnly? DueDate,
    Guid? StackId,
    IssueReleaseIntent? Release,
    bool? AgentEligible,
    IReadOnlyList<string?>? AcceptanceCriteria,
    Guid? StatusId,
    Guid? AreaId = null,
    Guid? AudienceId = null,
    string? Summary = null,
    bool? MustTest = null);
