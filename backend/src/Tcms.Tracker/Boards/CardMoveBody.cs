namespace Tcms.Tracker.Boards;

/// <summary>
/// The move's body. A column not named is one that cannot be found, not a malformed request, as in the Java. <c>StackId</c> names
/// the stack of an issue that has none, used only when the column's default status is the <c>DONE</c> role.
/// </summary>
internal sealed record CardMoveBody(Guid? ToColumnId, Guid? StackId);
