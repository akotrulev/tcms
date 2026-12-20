using Microsoft.AspNetCore.Mvc;

namespace Tcms.Tracker.Boards;

/// <summary>
/// <c>GET /boards/{boardId}/cards</c>' query string. No release filter: a board groups by release through its <c>RELEASE</c>
/// axis, which keeps every card on screen.
/// <c>Blocked</c> is answered <c>501</c> until plan 037 B4 implements it.
/// </summary>
internal sealed record BoardCardParameters(
    [FromQuery(Name = "labelId")] Guid[]? LabelId,
    [FromQuery(Name = "assigneeId")] Guid[]? AssigneeId,
    [FromQuery(Name = "epicKey")] string? EpicKey,
    [FromQuery(Name = "level")] string? Level,
    [FromQuery(Name = "priority")] string[]? Priority,
    [FromQuery(Name = "unparented")] bool? Unparented,
    [FromQuery(Name = "blocked")] bool? Blocked);
