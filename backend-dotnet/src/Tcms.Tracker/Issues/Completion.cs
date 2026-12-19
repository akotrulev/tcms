using Tcms.Http.Contract;

namespace Tcms.Tracker.Issues;

/// <summary>
/// An epic's completion, and the basis returned beside the number — the Java <c>Completion</c> (D8). Hours only when every counted
/// issue carries an estimate, else issues: a mix weighted by hours would read an epic higher the less it was planned.
/// </summary>
internal static class Completion
{
    public static IssueCompletion Of(IReadOnlyCollection<CountedIssue> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        var counted = children.Where(child => child.CountsTowardCompletion).ToList();
        var excluded = children.Count - counted.Count;
        if (counted.Count == 0)
        {
            return View(0, IssueCompletionBasis.COUNT, 0, 0, null, null, excluded);
        }

        var done = counted.Count(child => child.IsDone);
        if (counted.Any(child => child.EstimateHours is null))
        {
            // Integer division truncates, so 100% means done and nothing else does.
            return View(done * 100 / counted.Count, IssueCompletionBasis.COUNT, done, counted.Count, null, null, excluded);
        }

        var total = counted.Sum(child => child.EstimateHours.GetValueOrDefault());
        var finished = counted.Where(child => child.IsDone).Sum(child => child.EstimateHours.GetValueOrDefault());

        // Every counted issue estimated at zero is still estimated: 0% by hours, never a fall back to count.
        var percent = total == 0 ? 0 : (int)(finished * 100 / total);
        return View(percent, IssueCompletionBasis.ESTIMATE, done, counted.Count, finished, total, excluded);
    }

    private static IssueCompletion View(
        int percent, IssueCompletionBasis basis, int done, int total, double? hoursDone, double? hoursTotal, int excludedSpikes) =>
        new(basis, done, hoursDone, hoursTotal, excludedSpikes, percent, total);
}
