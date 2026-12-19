namespace Tcms.Integration.Tracker;

/// <summary>An issue to file, as sent. A missing title is a field error.</summary>
internal sealed record TrackerIssueBody(Guid? BindingId, string? Title, string? Description, Guid? ExecutionId);
