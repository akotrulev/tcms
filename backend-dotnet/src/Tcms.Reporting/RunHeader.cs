namespace Tcms.Reporting;

/// <summary>What a report may say about a run without leaving the fact log for anything else.</summary>
internal sealed record RunHeader(string Key, string Name);
