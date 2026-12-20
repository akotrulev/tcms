using Tcms.Http.Contract;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases;

/// <summary>One epic of a project: a row of the Java <c>RoadmapService.EPICS</c>. An epic carries no release (plan 036).</summary>
internal sealed record EpicRow(Guid Id, string Key, string Title, DateOnly? StartDate, DateOnly? TargetDate, string Kind);

/// <summary>
/// A lane per stack, each release at the day the server draws it on. The epics are not yet placed under a release: that needs
/// the descendants' release, which plan 036 B4 reads, so every epic is unscheduled until then.
/// </summary>
internal static class RoadmapLanes
{
    /// <param name="stacks">In the order the lanes are drawn.</param>
    /// <param name="releases">In the order each lane lists them.</param>
    public static Roadmap Of(
        IReadOnlyList<StackRef> stacks,
        IReadOnlyList<ReleaseRow> releases,
        IReadOnlyList<EpicRow> epics,
        IReadOnlyDictionary<Guid, int?> percentages,
        IReadOnlyDictionary<Guid, ReleaseVerdict> verdicts)
    {
        var byStack = releases.ToLookup(release => release.StackId);
        return new Roadmap(
            lanes: stacks
                .Select(stack => new RoadmapLane(
                    releases: byStack[stack.Id].Select(release => ViewOf(release, verdicts[release.Id])).ToList(),
                    stack: stack))
                .ToList(),
            unscheduled: epics.Select(epic => ViewOf(epic, percentages)).ToList());
    }

    /// <summary>The release on its roadmap lane. Its date is the day it is drawn on: the target while open, then the cut, then the close.</summary>
    private static RoadmapRelease ViewOf(ReleaseRow release, ReleaseVerdict verdict) => new(
        date: Instant.Of(DateOf(release)),
        epics: [],
        id: release.Id,
        status: Enum.Parse<ReleaseStatus>(release.Status),
        targetDate: Instant.Day(release.TargetDate),
        verdict: verdict,
        version: release.Version);

    private static DateTime? DateOf(ReleaseRow release) => release.Status switch
    {
        nameof(ReleaseStatus.CLOSED) => release.ClosedAt,
        nameof(ReleaseStatus.CUT) => release.CutAt,
        _ => release.TargetDate?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
    };

    public static RoadmapEpic ViewOf(EpicRow epic, IReadOnlyDictionary<Guid, int?> percentages) => new(
        completionPercent: percentages[epic.Id],
        key: epic.Key,
        startDate: Instant.Day(epic.StartDate),
        statusKind: Enum.Parse<IssueStatusKind>(epic.Kind),
        targetDate: Instant.Day(epic.TargetDate),
        title: epic.Title);
}
