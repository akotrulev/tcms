namespace Tcms.Tracker.Boards;

/// <summary>
/// The move's body. A column not named is one that cannot be found, not a malformed request, as in the Java. <c>StackId</c> is
/// answered <c>501</c> until plan 037 B4 implements it.
/// </summary>
internal sealed record CardMoveBody(Guid? ToColumnId, Guid? StackId);
