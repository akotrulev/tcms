using Microsoft.AspNetCore.Mvc;

namespace Tcms.Tracker.Boards;

/// <summary><c>GET /projects/{projectId}/backlog</c>' query string: the board's, and the release filter.</summary>
internal sealed record BacklogParameters(
    [FromQuery(Name = "labelId")] Guid[]? LabelId,
    [FromQuery(Name = "assigneeId")] Guid[]? AssigneeId,
    [FromQuery(Name = "epicKey")] string? EpicKey,
    [FromQuery(Name = "level")] string? Level,
    [FromQuery(Name = "priority")] string[]? Priority,
    [FromQuery(Name = "unparented")] bool? Unparented,
    [FromQuery(Name = "releaseId")] Guid? ReleaseId,
    [FromQuery(Name = "unscheduled")] bool? Unscheduled);
