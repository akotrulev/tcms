namespace Tcms.Tracker.Releases.Runbooks;

/// <summary>Notes ready to be stored: trimmed and within their limit.</summary>
/// <param name="Replaces">The revision the caller read, or null when they saw no notes.</param>
internal sealed record NotesContent(string Body, Guid? Replaces);
