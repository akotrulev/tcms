using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.Boards;

/// <summary>A board's cards in the lanes of its axis — the Java <c>lanesOf</c>. The catch-all lane has no key and is last.</summary>
internal static class BoardLanes
{
    public static IReadOnlyList<BoardLane> Of(SwimlaneBy axis, IReadOnlyList<BoardIssueCard> cards, ProjectCards facts)
    {
        if (axis == SwimlaneBy.NONE)
        {
            return [Lane(null, "All work", cards)];
        }

        var grouped = cards.Select(card => (Card: card, Groups: GroupsOf(axis, card, facts))).ToList();
        var lanes = grouped
            .SelectMany(entry => entry.Groups, (entry, group) => (Group: group, entry.Card))
            .GroupBy(entry => entry.Group, entry => entry.Card)
            .OrderBy(lane => lane.Key.Order).ThenBy(lane => lane.Key.Label, StringComparer.OrdinalIgnoreCase)
            .Select(lane => Lane(lane.Key.Key, lane.Key.Label, lane.ToList()))
            .ToList();
        var rest = grouped.Where(entry => entry.Groups.Count == 0).Select(entry => entry.Card).ToList();
        if (rest.Count > 0)
        {
            lanes.Add(Lane(null, CatchAll(axis), rest));
        }

        return lanes;
    }

    /// <summary>One lane's identity. <paramref name="Order"/> is for the priority axis: alphabetical would bury the urgent.</summary>
    private sealed record Group(string Key, string Label, int Order);

    private static IReadOnlyList<Group> GroupsOf(SwimlaneBy axis, BoardIssueCard card, ProjectCards facts) => axis switch
    {
        SwimlaneBy.EPIC => card.EpicKey is { } epic ? [new(epic, facts.TitleOfEpic(epic), 0)] : [],
        SwimlaneBy.ASSIGNEE => card.Assignee is { } assignee ? [new(assignee.Id.ToString(), assignee.DisplayName, 0)] : [],
        SwimlaneBy.LABEL => card.Labels.Select(label => new Group(label.Id.ToString(), label.Name, 0)).ToList(),
        SwimlaneBy.PRIORITY => card.Priority is { } priority ? [new(priority.ToString(), priority.ToString(), (int)priority)] : [],
        SwimlaneBy.RELEASE =>
            facts.ReleaseOfCard(card.Key) is { } release ? [new(release.Id.ToString(), release.Version, 0)] : [],
        _ => throw new InvalidOperationException($"{axis} is not a lane axis."),
    };

    private static string CatchAll(SwimlaneBy axis) => axis switch
    {
        SwimlaneBy.EPIC => "No epic",
        SwimlaneBy.ASSIGNEE => "Unassigned",
        SwimlaneBy.LABEL => "No label",
        SwimlaneBy.RELEASE => "Unscheduled",
        _ => "Other",
    };

    private static BoardLane Lane(string? key, string label, IReadOnlyList<BoardIssueCard> cards) =>
        new(
            cards,
            Completion.Of(cards
                .Select(card => new CountedIssue(card.CountsTowardCompletion, card.Status.Kind, card.EstimateHours))
                .ToList()),
            key,
            label);
}
