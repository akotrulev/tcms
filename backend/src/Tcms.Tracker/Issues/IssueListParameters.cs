using Microsoft.AspNetCore.Mvc;

namespace Tcms.Tracker.Issues;

/// <summary>
/// <c>GET /issues</c>' query string. <c>level</c> is text so that an unknown one is answered by name. <c>Blocked</c> is answered
/// <c>501</c> until plan 037 B3 implements it.
/// </summary>
internal sealed record IssueListParameters(
    [FromQuery(Name = "projectId")] Guid ProjectId,
    [FromQuery(Name = "level")] string? Level,
    [FromQuery(Name = "epicKey")] string? EpicKey,
    [FromQuery(Name = "parentKey")] string? ParentKey,
    [FromQuery(Name = "statusId")] Guid[]? StatusId,
    [FromQuery(Name = "assigneeId")] Guid[]? AssigneeId,
    [FromQuery(Name = "unparented")] bool? Unparented,
    [FromQuery(Name = "agentEligible")] bool? AgentEligible,
    [FromQuery(Name = "sort")] string? Sort,
    [FromQuery(Name = "releaseId")] Guid? ReleaseId,
    [FromQuery(Name = "blocked")] bool? Blocked);
