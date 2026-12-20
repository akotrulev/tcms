namespace Tcms.Reporting.Analytics;

/// <summary>A release's identity and its burn-up baseline.</summary>
internal sealed record ReleaseBaseline(Guid ReleaseId, string Version, DateTimeOffset CreatedAt, bool Closed);
