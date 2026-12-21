using System.Text.Json.Nodes;

namespace Tcms.Tracker.Issues;

/// <summary>What a change of stack, target release and "in the release" writes to an issue's history and counts, in one place for every writer.</summary>
internal static class PlacementHistory
{
    /// <summary>One entry per stack, target and include change: the action and what it carries.</summary>
    public static IReadOnlyList<(string Action, JsonObject Changes)> Entries(
        string issueKey, IssuePlacement before, IssuePlacement after, StackFacts? stack)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var entries = new List<(string, JsonObject)>();
        if (before.StackId != after.StackId)
        {
            entries.Add((
                "issue.stack_set",
                new JsonObject
                {
                    ["key"] = issueKey,
                    ["stackId"] = after.StackId,
                    ["stack"] = after.StackId is null ? null : stack?.Name,
                    ["previousStackId"] = before.StackId,
                }));
        }

        if (before.ReleaseId != after.ReleaseId)
        {
            entries.Add((
                after.ReleaseId is null ? "issue.release_left" : "issue.release_targeted",
                new JsonObject
                {
                    ["key"] = issueKey,
                    ["releaseId"] = after.ReleaseId,
                    ["version"] = stack?.OpenRelease is { } open && open.Id == after.ReleaseId ? open.Version : null,
                    ["previousReleaseId"] = before.ReleaseId,
                }));
        }

        if (before.Included != after.Included)
        {
            entries.Add((
                after.Included ? "issue.release_included" : "issue.release_excluded",
                new JsonObject { ["key"] = issueKey, ["releaseId"] = after.ReleaseId }));
        }

        return entries;
    }

    public static void Count(IssuePlacement before, IssuePlacement after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (before.StackId != after.StackId)
        {
            CountChange("stack");
        }

        if (before.ReleaseId != after.ReleaseId)
        {
            CountChange(after.ReleaseId is null ? "leave" : "target");
        }

        if (before.Included != after.Included)
        {
            CountChange(after.Included ? "include" : "exclude");
        }
    }

    private static void CountChange(string change) =>
        TrackerTelemetry.IssuePlacementsChanged.Add(1, new KeyValuePair<string, object?>("change", change));
}
