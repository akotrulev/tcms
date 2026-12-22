using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.Sorting;

/// <summary>How one waiting issue reads to a sorting run. Pure.</summary>
internal static class SortingBatches
{
    public const int MaxBatch = 20;

    public const int MaxDescription = 4000;

    /// <summary>Opaque to the caller: the instant of the request the run is answering, empty for an issue that is not waiting.</summary>
    public static string Revision(IssueRow issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return issue.SortRequestedAt?.ToString("O", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }

    /// <summary>At most <see cref="MaxDescription"/> characters, never ending in half of a surrogate pair.</summary>
    public static string? Cut(string? description)
    {
        if (description is null || description.Length <= MaxDescription)
        {
            return description;
        }

        var length = char.IsHighSurrogate(description[MaxDescription - 1]) ? MaxDescription - 1 : MaxDescription;
        return description[..length];
    }

    public static SortingBatchIssue Issue(
        IssueRow issue,
        string typeName,
        string? parentTitle,
        IReadOnlyList<string> pullRequestTitles,
        IReadOnlyList<SortingField> fillable,
        SortingVocabulary vocabulary,
        IReadOnlyDictionary<Guid, string> stacks)
    {
        ArgumentNullException.ThrowIfNull(issue);
        ArgumentNullException.ThrowIfNull(vocabulary);
        ArgumentNullException.ThrowIfNull(stacks);
        return new SortingBatchIssue(
            acceptanceCriteria: [.. CriteriaColumn.Parse(issue.AcceptanceCriteria).Select(criterion => criterion.Text)],
            area: NameOf(vocabulary.Areas, issue.AreaId),
            audience: NameOf(vocabulary.Audiences, issue.AudienceId),
            description: Cut(issue.Description),
            fillable: fillable,
            key: issue.IssueKey,
            parentTitle: parentTitle,
            pullRequestTitles: pullRequestTitles,
            revision: Revision(issue),
            stack: NameOf(stacks, issue.StackId),
            summary: issue.Summary,
            title: issue.Title,
            type: typeName);
    }

    private static string? NameOf(IReadOnlyDictionary<Guid, string> names, Guid? id) =>
        id is { } value ? names.GetValueOrDefault(value) : null;
}
