using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.Boards;

/// <summary>The board's query string and the backlog's, read once: one filter serves both (the Java <c>BoardFilters</c>).</summary>
internal static class BoardFilters
{
    /// <returns>The filter, or the field errors that stop it being one.</returns>
    public static (BoardCardFilter Filter, IReadOnlyDictionary<string, IReadOnlyList<string>>? Errors) Parse(BacklogParameters query)
    {
        var unscheduled = query.Unscheduled ?? false;
        if (query.ReleaseId is not null && unscheduled)
        {
            // Answered as the empty intersection it would look like a project with nothing left to do.
            return Refused(FieldErrors.One("unscheduled", "Filter to a release or to the unscheduled work, not to both."));
        }

        var level = IssueEndpoints.LevelNamed(query.Level);
        if (level is null && query.Level is not null)
        {
            return Refused(IssueEndpoints.UnknownLevel(query.Level));
        }

        var priorities = (query.Priority ?? []).Select(PriorityNamed).ToList();
        if (priorities.Contains(null))
        {
            return Refused(FieldErrors.One("priority", "Not a priority. Valid values: CRITICAL, HIGH, MEDIUM, LOW."));
        }

        var filter = new BoardCardFilter(
            query.LabelId ?? [],
            query.AssigneeId ?? [],
            query.EpicKey,
            level,
            priorities.OfType<Priority>().ToList(),
            query.Unparented ?? false,
            query.ReleaseId,
            unscheduled);
        return (filter, null);
    }

    private static (BoardCardFilter, IReadOnlyDictionary<string, IReadOnlyList<string>>?) Refused(
        IReadOnlyDictionary<string, IReadOnlyList<string>> errors) => (BoardCardFilter.None, errors);

    private static Priority? PriorityNamed(string text) => text.Trim().ToUpperInvariant() switch
    {
        "CRITICAL" => Priority.CRITICAL,
        "HIGH" => Priority.HIGH,
        "MEDIUM" => Priority.MEDIUM,
        "LOW" => Priority.LOW,
        _ => null,
    };
}
