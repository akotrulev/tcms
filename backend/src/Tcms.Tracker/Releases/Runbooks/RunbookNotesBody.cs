namespace Tcms.Tracker.Releases.Runbooks;

/// <summary><c>RunbookNotesInput</c> as bound: every member nullable, so a missing one is a field error and not a default.</summary>
internal sealed record RunbookNotesBody(string? Body, Guid? Replaces);
