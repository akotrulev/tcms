using Tcms.Http.Contract;

namespace Tcms.Tracker.Issues;

/// <summary>
/// <c>PATCH /issues/{key}</c>'s <c>IssueUpdate</c>, read beside a <see cref="Tcms.Http.PatchBody"/> that tells an absent member from
/// an explicit <c>null</c>. No status: a move goes through <c>POST /issues/{key}/transitions</c>.
/// </summary>
internal sealed record IssueUpdateBody(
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
    string? PrUrl,
    IReadOnlyList<CriterionBody?>? AcceptanceCriteria,
    Guid? AreaId = null,
    Guid? AudienceId = null,
    string? Summary = null,
    bool? MustTest = null);
