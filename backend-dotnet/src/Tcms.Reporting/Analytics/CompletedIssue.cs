namespace Tcms.Reporting.Analytics;

/// <summary>One completed issue, reduced to its type and its elapsed days.</summary>
internal sealed record CompletedIssue(string TypeName, double ElapsedDays);
