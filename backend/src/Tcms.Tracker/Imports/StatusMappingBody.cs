namespace Tcms.Tracker.Imports;

/// <summary>One line of the confirmed mapping as sent: a source status, by name, onto one of this project's.</summary>
internal sealed record StatusMappingBody(string? SourceStatusName = null, Guid? TargetStatusId = null);
