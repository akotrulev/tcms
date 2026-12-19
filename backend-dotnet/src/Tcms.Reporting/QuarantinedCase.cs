namespace Tcms.Reporting;

/// <summary>One quarantined case, as a report may speak about it.</summary>
public sealed record QuarantinedCase(Guid CaseId, CaseLabel Label, string Reason, DateTimeOffset QuarantinedAt);
