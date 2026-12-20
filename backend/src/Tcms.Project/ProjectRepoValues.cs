namespace Tcms.Project;

/// <summary>A repository's five values after validation: each present, trimmed and under its ceiling.</summary>
public sealed record ProjectRepoValues(string Name, string Url, string DefaultBranch, string Subdirectory, string BuildCommand);
