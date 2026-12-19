using Tcms.Execution.Persistence;

namespace Tcms.Execution.Plans;

/// <summary>
/// What a plan's scope is, and the one definition of "the same scope" — the Java <c>PlanScope</c>, shared by the response, the
/// version snapshot and the rows written. Equal by content.
/// </summary>
internal sealed record PlanScope(
    IReadOnlyList<Guid> SuiteIds,
    IReadOnlyList<Guid> CaseIds,
    IReadOnlyList<string> Tags,
    IReadOnlyList<PlanScope.Section> Sections)
{
    /// <summary>One named part of a plan, holding the same three kinds of reference.</summary>
    internal sealed record Section(
        string Name, int Position, IReadOnlyList<Guid> SuiteIds, IReadOnlyList<Guid> CaseIds, IReadOnlyList<string> Tags)
    {
        public bool IsEmpty() => SuiteIds.Count == 0 && CaseIds.Count == 0 && Tags.Count == 0;

        public bool Equals(Section? other) =>
            other is not null && Name == other.Name && Position == other.Position
            && SuiteIds.SequenceEqual(other.SuiteIds) && CaseIds.SequenceEqual(other.CaseIds)
            && Tags.SequenceEqual(other.Tags, StringComparer.Ordinal);

        public override int GetHashCode() => HashCode.Combine(Name, Position, SuiteIds.Count, CaseIds.Count, Tags.Count);
    }

    public static PlanScope Empty() => new([], [], [], []);

    /// <summary>The unsectioned arms sorted and deduped, nulls dropped; the sections as given.</summary>
    public static PlanScope Of(
        IEnumerable<Guid?>? suiteIds, IEnumerable<Guid?>? caseIds, IEnumerable<string?>? tags, IReadOnlyList<Section>? sections) =>
        new(SortedIds(suiteIds), SortedIds(caseIds), SortedTags(tags), sections is null ? [] : [.. sections]);

    /// <summary>
    /// Stored lines read back: sections ordered by their ordinal and renumbered from 0, each arm sorted. A line with no target keeps
    /// an empty section.
    /// </summary>
    public static PlanScope OfItems(IEnumerable<PlanScopeItem> items)
    {
        var ordered = items
            .OrderBy(item => item.Ordinal)
            .ThenBy(item => item.SectionName ?? string.Empty, StringComparer.Ordinal)
            .ToList();
        var unsectioned = ordered.Where(item => item.SectionName is null).ToList();
        var sections = ordered
            .Where(item => item.SectionName is not null)
            .GroupBy(item => item.SectionName!, StringComparer.Ordinal)
            .Select((group, position) => new Section(
                group.Key,
                position,
                SortedIds(group.Select(item => item.SuiteId)),
                SortedIds(group.Select(item => item.CaseId)),
                SortedTags(group.Select(item => item.Tag))))
            .ToList();
        return Of(
            unsectioned.Select(item => item.SuiteId),
            unsectioned.Select(item => item.CaseId),
            unsectioned.Select(item => item.Tag),
            sections);
    }

    /// <summary>The number of lines written, not of targets: an empty section is one.</summary>
    public int ItemCount() =>
        SuiteIds.Count + CaseIds.Count + Tags.Count
        + Sections.Sum(section => section.IsEmpty() ? 1 : section.SuiteIds.Count + section.CaseIds.Count + section.Tags.Count);

    public IReadOnlyList<Guid> AllSuiteIds() => [.. SuiteIds, .. Sections.SelectMany(section => section.SuiteIds)];

    public IReadOnlyList<Guid> AllCaseIds() => [.. CaseIds, .. Sections.SelectMany(section => section.CaseIds)];

    public bool Equals(PlanScope? other) =>
        other is not null && SuiteIds.SequenceEqual(other.SuiteIds) && CaseIds.SequenceEqual(other.CaseIds)
        && Tags.SequenceEqual(other.Tags, StringComparer.Ordinal) && Sections.SequenceEqual(other.Sections);

    public override int GetHashCode() => HashCode.Combine(SuiteIds.Count, CaseIds.Count, Tags.Count, Sections.Count);

    private static List<Guid> SortedIds(IEnumerable<Guid?>? ids) =>
        ids is null ? [] : [.. ids.OfType<Guid>().Distinct().Order()];

    private static List<string> SortedTags(IEnumerable<string?>? tags) =>
        tags is null ? [] : [.. tags.OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}
