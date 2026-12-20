using Tcms.Http.Contract;

namespace Tcms.Tracker.Issues;

/// <summary>
/// <c>POST /issues</c>' <c>IssueInput</c>, with every member nullable so an absent one is named in a field error and not
/// defaulted. No key: it is the server's. <c>StatusId</c> is answered <c>501</c> until plan 037 B3 implements it.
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
    Guid? StatusId);
