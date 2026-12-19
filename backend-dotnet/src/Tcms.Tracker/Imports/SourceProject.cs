namespace Tcms.Tracker.Imports;

/// <summary>One project the credential can see. <paramref name="Key"/> is the prefix imported issues keep.</summary>
public sealed record SourceProject(string Key, string Name, int IssueCount);
