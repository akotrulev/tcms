namespace Tcms.Tracker.Releases;

/// <summary>One issue of an area as the split orders it: its number, its audience's place in the project's list and its parent's number.</summary>
internal sealed record SplitIssue(long Number, int? AudiencePosition, long? ParentNumber);

/// <summary>
/// Which part of its area each issue of one area goes to (plan 041 §2). Pure. Issues are ordered by audience, parent, then number,
/// none last. An area within the limit is one part. A larger one is filled run by run, a run being the consecutive issues of one
/// audience and parent: a run that fits the current part goes into it, one that fits only an empty part starts the next, and one
/// larger than a part fills the current one and goes on into the next.
/// </summary>
internal static class AreaSplit
{
    /// <param name="limit">The most issues a part holds, or null to split nothing.</param>
    /// <returns>Each issue's part, from 1, by its number.</returns>
    public static IReadOnlyDictionary<long, short> Of(IReadOnlyCollection<SplitIssue> issues, int? limit)
    {
        ArgumentNullException.ThrowIfNull(issues);
        var ordered = issues
            .OrderBy(issue => issue.AudiencePosition ?? int.MaxValue)
            .ThenBy(issue => issue.ParentNumber ?? long.MaxValue)
            .ThenBy(issue => issue.Number)
            .ToList();
        if (limit is not { } most)
        {
            return ordered.ToDictionary(issue => issue.Number, _ => (short)1);
        }

        var parts = new Dictionary<long, short>(ordered.Count);
        short part = 1;
        var used = 0;
        foreach (var run in RunsOf(ordered))
        {
            if (used + run.Count > most && run.Count <= most)
            {
                part++;
                used = 0;
            }

            foreach (var issue in run)
            {
                if (used == most)
                {
                    part++;
                    used = 0;
                }

                parts[issue.Number] = part;
                used++;
            }
        }

        return parts;
    }

    /// <summary>An issue with no parent is a run of its own.</summary>
    private static List<List<SplitIssue>> RunsOf(IReadOnlyList<SplitIssue> ordered)
    {
        var runs = new List<List<SplitIssue>>();
        foreach (var issue in ordered)
        {
            if (runs is [.., var last]
                && issue.ParentNumber is not null
                && issue.ParentNumber == last[0].ParentNumber
                && issue.AudiencePosition == last[0].AudiencePosition)
            {
                last.Add(issue);
            }
            else
            {
                runs.Add([issue]);
            }
        }

        return runs;
    }
}
