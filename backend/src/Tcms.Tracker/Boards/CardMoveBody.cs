namespace Tcms.Tracker.Boards;

/// <summary>The move's body. A column not named is one that cannot be found, not a malformed request, as in the Java.</summary>
internal sealed record CardMoveBody(Guid? ToColumnId);
