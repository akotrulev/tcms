namespace Tcms.Tracker.Issues;

/// <summary>
/// The nudge that the work under an epic is finished — the Java <c>EpicStatus</c> (021 D-d). Never a transition. An epic with no
/// counted stories is not done, and a spike never decides.
/// </summary>
internal static class EpicStatus
{
    public static bool AllStoriesDone(IReadOnlyCollection<CountedIssue> children)
    {
        ArgumentNullException.ThrowIfNull(children);
        var counted = children.Where(child => child.CountsTowardCompletion).ToList();
        return counted.Count > 0 && counted.All(child => child.IsDone);
    }
}
