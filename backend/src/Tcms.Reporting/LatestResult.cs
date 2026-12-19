namespace Tcms.Reporting;

/// <summary>One case's most recent recorded result in a project.</summary>
internal sealed record LatestResult(string StatusKind, bool CountsAsPass, DateTimeOffset? ExecutedAt);
