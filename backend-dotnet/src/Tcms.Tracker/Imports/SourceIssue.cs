namespace Tcms.Tracker.Imports;

/// <summary>One issue as the source holds it, read whole.</summary>
/// <param name="Key">The source's key, verbatim; it survives the import as <c>issue.issue_key</c>.</param>
/// <param name="ParentKey">The source's parent, by key until every issue has an id.</param>
/// <param name="EpicKey">Jira's separate epic link.</param>
/// <param name="RankPosition">The source's own backlog position.</param>
/// <param name="CreatedAt">Null when the source's date cannot be read.</param>
public sealed record SourceIssue(
    string Key,
    string TypeName,
    string StatusName,
    string Title,
    string? Description,
    string? ParentKey,
    string? EpicKey,
    string? AssigneeEmail,
    string? ReporterEmail,
    IReadOnlyList<string> Labels,
    IReadOnlyList<string> FixVersions,
    IReadOnlyList<string> SprintNames,
    int RankPosition,
    DateTimeOffset? CreatedAt,
    IReadOnlyList<SourceComment> Comments);
