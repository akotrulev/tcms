using Tcms.Http.Contract;

namespace Tcms.Time;

/// <summary>Who a period reaches in the approval queue, and what its row there totals (016 D-i).</summary>
internal static class TimesheetRules
{
    /// <summary>
    /// Whether an approver of <paramref name="approvable"/> may decide a period whose entries name
    /// <paramref name="entryProjectIds"/>: at least one of them, approving the whole period. A period naming no project at all is
    /// approvable by anybody holding the key somewhere, since there is nothing else to key it on.
    /// </summary>
    public static bool IsApprovableBy(IEnumerable<Guid?> entryProjectIds, IReadOnlyDictionary<Guid, string> approvable)
    {
        var named = entryProjectIds.OfType<Guid>().ToList();
        return named.Count == 0 || named.Any(approvable.ContainsKey);
    }

    /// <summary>
    /// Hours per project, for the approver's own projects, in the order the entries first name them. They need not add up to the
    /// period's hours: a project-less entry and one on a project the approver does not hold have no row.
    /// </summary>
    public static IReadOnlyList<ProjectTotals> Totals(
        IEnumerable<(Guid? ProjectId, decimal Hours)> entries, IReadOnlyDictionary<Guid, string> approvable) =>
        [
            .. entries
                .Where(entry => entry.ProjectId is { } projectId && approvable.ContainsKey(projectId))
                .GroupBy(entry => entry.ProjectId!.Value)
                .Select(project => new ProjectTotals((double)project.Sum(entry => entry.Hours), approvable[project.Key])),
        ];
}
