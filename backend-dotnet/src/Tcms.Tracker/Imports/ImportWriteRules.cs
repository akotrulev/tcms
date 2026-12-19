using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Tracker.Boards;
using Tcms.Tracker.Issues;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using IssueTypeEntity = Tcms.Tracker.Persistence.IssueType;

namespace Tcms.Tracker.Imports;

/// <summary>The pure half of the Java <c>ImportWriter</c>: what a snapshot becomes in one project.</summary>
internal static class ImportWriteRules
{
    /// <summary>
    /// Epics, then stories, then tasks, in the source's order inside each level: a parent is written before the child that
    /// names it. An issue of a type the snapshot does not list sorts as a story.
    /// </summary>
    public static IReadOnlyList<SourceIssue> InParentOrder(
        IReadOnlyList<SourceIssue> issues, IReadOnlyDictionary<string, IssueTypeEntity> typesByName) =>
        [
            .. issues.OrderBy(issue => typesByName.TryGetValue(ImportNames.Key(issue.TypeName), out var type)
                ? IssueCatalogue.LevelOf(type)
                : IssueLevel.STORY),
        ];

    /// <summary>The source's parent, else its epic link; null for one that is not among the issues already written.</summary>
    public static Guid? ParentOf(SourceIssue issue, IReadOnlyDictionary<string, Guid> idsBySourceKey) =>
        WrittenAs(issue.ParentKey, idsBySourceKey) ?? WrittenAs(issue.EpicKey, idsBySourceKey);

    /// <summary>An issue has one release, so the first of the source's versions that became one here.</summary>
    public static Guid? FirstRelease(SourceIssue issue, IReadOnlyDictionary<string, Guid> releaseIds) =>
        issue.FixVersions
            .Select(version => releaseIds.TryGetValue(ImportNames.Key(version), out var id) ? id : (Guid?)null)
            .FirstOrDefault(id => id is not null);

    /// <summary>The label names one issue carries: its own, and its sprints when each is kept as a label.</summary>
    public static IEnumerable<string> LabelNames(SourceIssue issue, bool labelPerSprint) =>
        labelPerSprint ? issue.Labels.Concat(issue.SprintNames) : issue.Labels;

    /// <summary>The distinct labels of one issue, found under the name each was stored as.</summary>
    public static IReadOnlyList<Guid> LabelIds(
        SourceIssue issue, bool labelPerSprint, IReadOnlyDictionary<string, Guid> labelIds) =>
        [
            .. LabelNames(issue, labelPerSprint)
                .Select(name => labelIds.TryGetValue(LabelRules.ImportedName(name), out var id) ? id : (Guid?)null)
                .OfType<Guid>()
                .Distinct(),
        ];

    /// <summary>
    /// Everybody the source named, matched or not: a report listing only matches could not be told from one that never looked.
    /// Keyed by address, or by name for somebody whose address the source will not disclose.
    /// </summary>
    /// <param name="members">The members of this company among those addresses; an account elsewhere is no match.</param>
    public static OrderedDictionary<string, ImportedPerson> People(
        IReadOnlyList<SourcePerson> people, IReadOnlyList<MemberByEmail> members)
    {
        var byEmail = members.ToDictionary(member => member.Email, ImportNames.Comparer);
        var matched = new OrderedDictionary<string, ImportedPerson>(ImportNames.Comparer);
        foreach (var person in people)
        {
            var email = ImportNames.Key(person.Email);
            var member = email.Length == 0 ? null : byEmail.GetValueOrDefault(email);
            matched[email.Length == 0 ? ImportNames.Key(person.SourceName) : email] =
                new ImportedPerson(member is not null, person.SourceName, member?.UserId, member?.DisplayName);
        }

        return matched;
    }

    /// <summary>The account behind an address, or null.</summary>
    public static Guid? UserOf(string? email, IReadOnlyDictionary<string, ImportedPerson> people) =>
        people.TryGetValue(ImportNames.Key(email), out var person) ? person.UserId : null;

    /// <summary>
    /// The mapping as it was applied, each target's name and kind captured now so the report outlives them. A line's count is
    /// its target's: two source statuses on one target each show the sum, as the Java report does.
    /// </summary>
    public static IReadOnlyList<AppliedStatusMapping> Applied(
        IReadOnlyList<StatusMappingBody> mapping,
        IReadOnlyDictionary<string, IssueStatusRow> targets,
        IReadOnlyDictionary<Guid, int> issuesByStatus)
    {
        var applied = new List<AppliedStatusMapping>(mapping.Count);
        foreach (var entry in mapping)
        {
            if (targets.TryGetValue(ImportNames.Key(entry.SourceStatusName), out var target))
            {
                applied.Add(new AppliedStatusMapping(
                    issuesByStatus.GetValueOrDefault(target.Id), entry.SourceStatusName ?? string.Empty, target.Id,
                    IssueCatalogue.KindOf(target), target.Name));
            }
        }

        return applied;
    }

    private static Guid? WrittenAs(string? sourceKey, IReadOnlyDictionary<string, Guid> idsBySourceKey) =>
        sourceKey is not null && idsBySourceKey.TryGetValue(sourceKey, out var id) ? id : null;
}
