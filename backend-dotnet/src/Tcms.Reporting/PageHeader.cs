namespace Tcms.Reporting;

/// <summary>What a report prints about the document it was computed over; the version is the one current at computation time.</summary>
public sealed record PageHeader(string Key, string Title, string Status, int VersionNo);
