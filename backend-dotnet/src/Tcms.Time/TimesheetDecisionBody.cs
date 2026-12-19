namespace Tcms.Time;

/// <summary>
/// <c>TimesheetDecisionInput</c> with <c>decision</c> as a string, so that an unknown one reads as a field error rather than as a
/// body that cannot be read.
/// </summary>
internal sealed record TimesheetDecisionBody(string? Decision, string? Note);
