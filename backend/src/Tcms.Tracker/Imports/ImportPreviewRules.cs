using Tcms.Http.Contract;
using Tcms.Tracker.Persistence;

namespace Tcms.Tracker.Imports;

/// <summary>
/// The pure half of the Java <c>ImportPreviewService</c>: a snapshot and this project's workflow become the preview. No
/// provider appears here.
/// </summary>
internal static class ImportPreviewRules
{
    private const int MaxReportedCollisions = 10;

    /// <summary>
    /// The one derivation of which project type a source type becomes, by name and then by level; the run writes what the
    /// preview showed.
    /// </summary>
    /// <exception cref="InvalidOperationException">The project has no type at that level: its workflow was emptied.</exception>
    public static IssueType MatchType(SourceType source, IReadOnlyList<IssueType> projectTypes)
    {
        var level = LevelOf(source).ToString();
        return projectTypes.FirstOrDefault(type => string.Equals(type.Name, source.Name, StringComparison.OrdinalIgnoreCase))
            ?? projectTypes.FirstOrDefault(type => type.Level == level)
            ?? throw new InvalidOperationException($"The project has no issue type at level {level}.");
    }

    public static PreviewTypeRow TypeRow(SourceType source, IReadOnlyList<IssueType> projectTypes)
    {
        var target = MatchType(source, projectTypes);
        return new PreviewTypeRow(
            count: source.Count,
            countsTowardCompletion: target.CountsTowardCompletion,
            sourceTypeName: source.Name,
            targetLevel: Enum.Parse<IssueLevel>(target.Level),
            targetTypeId: target.Id,
            targetTypeName: target.Name);
    }

    /// <summary>A suggestion on an equal name, and never a decision: a run refuses a status nobody mapped.</summary>
    public static PreviewStatusRow StatusRow(SourceStatus source, IReadOnlyList<IssueStatus> projectStatuses)
    {
        var matched = projectStatuses.FirstOrDefault(
            status => string.Equals(status.Name, source.Name, StringComparison.OrdinalIgnoreCase));
        return new PreviewStatusRow(source.Count, matched is not null, source.Name, matched?.Id);
    }

    public static ImportPreviewTotals Totals(SourceProjectSnapshot snapshot) =>
        new(
            comments: snapshot.Issues.Sum(issue => issue.Comments.Count),
            fixVersions: snapshot.Versions.Count,
            historyEntries: snapshot.HistoryEntryCount,
            issues: snapshot.Issues.Count,
            labels: snapshot.Issues.SelectMany(issue => issue.Labels).Distinct(StringComparer.Ordinal).Count(),
            // Issues holding a sprint, not distinct sprints: the same footing as a dropped field's value count.
            sprintValues: snapshot.Issues.Count(issue => issue.SprintNames.Count > 0));

    /// <summary>The prefix imported keys keep, from the keys themselves rather than from what was typed.</summary>
    public static string KeyPrefix(SourceProjectSnapshot snapshot, string requested) =>
        snapshot.Issues.Select(issue => issue.Key).FirstOrDefault(key => key.Contains('-', StringComparison.Ordinal)) is { } key
            ? key[..key.IndexOf('-', StringComparison.Ordinal)]
            : requested;

    public static ImportBlocker TooManyIssues(int found, int maxIssues) =>
        new(
            $"That project holds {found} issues and this instance imports at most {maxIssues} in one run.",
            [],
            ImportBlockerKind.TOO_MANY_ISSUES);

    /// <param name="found">The issues actually read, checked again: a project can grow between the count and the read.</param>
    public static IReadOnlyList<ImportBlocker> Blockers(
        int found, int maxIssues, IReadOnlyList<string> collidingKeys, bool alreadyImported)
    {
        var blockers = new List<ImportBlocker>();
        if (found > maxIssues)
        {
            blockers.Add(TooManyIssues(found, maxIssues));
        }

        if (collidingKeys.Count > 0)
        {
            blockers.Add(new ImportBlocker(
                $"{collidingKeys.Count} of the source's issue keys already exist in this company. Imported issues keep their "
                + "original key, so the import cannot create a second one.",
                [.. collidingKeys.Take(MaxReportedCollisions)],
                ImportBlockerKind.KEY_COLLISION));
        }

        if (alreadyImported)
        {
            blockers.Add(new ImportBlocker(
                "This source project has already been imported into this project. There is no delta import: re-importing "
                + "would try to create every issue a second time.",
                [],
                ImportBlockerKind.ALREADY_IMPORTED));
        }

        return blockers;
    }

    private static IssueLevel LevelOf(SourceType source) =>
        source.Subtask ? IssueLevel.TASK
        : string.Equals(source.Name, "epic", StringComparison.OrdinalIgnoreCase) ? IssueLevel.EPIC
        : IssueLevel.STORY;
}
