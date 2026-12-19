using Tcms.Http.Contract;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases;

/// <summary>One epic of a project: a row of the Java <c>RoadmapService.EPICS</c>.</summary>
internal sealed record EpicRow(
    Guid Id, string Key, string Title, DateOnly? StartDate, DateOnly? TargetDate, Guid? ReleaseId, string Kind);

/// <summary>
/// Epics under their releases. One with no release, or with no date at all, is unscheduled and is not repeated under a release: it
/// cannot be drawn as a bar there.
/// </summary>
internal static class RoadmapLanes
{
    /// <param name="releases">In the order the lanes are drawn.</param>
    /// <param name="epics">In the order each lane lists them.</param>
    public static Roadmap Of(
        IReadOnlyList<ReleaseRow> releases,
        IReadOnlyList<EpicRow> epics,
        IReadOnlyDictionary<Guid, int?> percentages,
        IReadOnlyDictionary<Guid, ReleaseVerdict> verdicts)
    {
        var placed = epics.ToLookup(
            epic => epic.StartDate is null && epic.TargetDate is null ? null : epic.ReleaseId,
            epic => ViewOf(epic, percentages));
        return new Roadmap(
            releases: releases
                .Select(release => new RoadmapRelease(
                    epics: placed[release.Id].ToList(),
                    id: release.Id,
                    status: Enum.Parse<ReleaseStatus>(release.Status),
                    targetDate: Instant.Day(release.TargetDate),
                    verdict: verdicts[release.Id],
                    version: release.Version))
                .ToList(),
            unscheduled: placed[null].ToList());
    }

    public static RoadmapEpic ViewOf(EpicRow epic, IReadOnlyDictionary<Guid, int?> percentages) => new(
        completionPercent: percentages[epic.Id],
        key: epic.Key,
        releaseId: epic.ReleaseId,
        startDate: Instant.Day(epic.StartDate),
        statusKind: Enum.Parse<IssueStatusKind>(epic.Kind),
        targetDate: Instant.Day(epic.TargetDate),
        title: epic.Title);
}
