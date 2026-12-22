using System.Diagnostics.CodeAnalysis;
using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The rules of the steps a cut release takes (plan 043 §2): the production mark, the smoke test and the close, in the order
/// they refuse. Pure.
/// </summary>
internal static class ReleaseStepRules
{
    private const string Unpassed = "Send the keys of the issues that have not passed, or an empty list.";

    /// <summary>The releases one request takes: the one on the path, then those of <c>also</c> in the order it names them.</summary>
    /// <returns>False and the fields at fault when a list is missing, an entry names no release or one is named twice.</returns>
    public static bool TryReadChoices(
        Guid releaseId,
        ReleaseStepBody? body,
        [NotNullWhen(true)] out IReadOnlyList<StepChoice>? choices,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        choices = null;
        if (body?.UnpassedKeys is not { } own)
        {
            refused = FieldErrors.One("unpassedKeys", Unpassed);
            return false;
        }

        var read = new List<StepChoice> { new(releaseId, own) };
        var named = new HashSet<Guid> { releaseId };
        foreach (var (further, index) in (body.Also ?? []).Select((further, index) => (further, index)))
        {
            if (further?.ReleaseId is not { } id)
            {
                refused = FieldErrors.One($"also[{index}].releaseId", "Name the release to take with this one.");
                return false;
            }

            if (!named.Add(id))
            {
                refused = FieldErrors.One($"also[{index}].releaseId", "Name each release once.");
                return false;
            }

            if (further.UnpassedKeys is not { } keys)
            {
                refused = FieldErrors.One($"also[{index}].unpassedKeys", Unpassed);
                return false;
            }

            read.Add(new StepChoice(id, keys));
        }

        choices = read;
        refused = null;
        return true;
    }

    /// <summary>Null for a cut release that is not in production yet.</summary>
    public static StepRefusal? MarkRefusal(ReleaseStatus status, string version, bool inProduction) =>
        StateRefusal(status, version) ?? (inProduction ? new StepRefusal.AlreadyInProduction() : null);

    /// <summary>Null for a cut release in production, which alone takes a smoke test or has its mark undone.</summary>
    public static StepRefusal? InProductionRefusal(ReleaseStatus status, string version, bool inProduction) =>
        StateRefusal(status, version) ?? (inProduction ? null : new StepRefusal.NotInProduction());

    /// <summary>The first thing that keeps a release from closing, or null when nothing does.</summary>
    /// <param name="smoke">The current smoke test's result, or null when there is none.</param>
    /// <param name="mustTestBlocking">The must-test issues that have not passed.</param>
    public static StepRefusal? CloseRefusal(
        ReleaseStatus status,
        string version,
        bool inProduction,
        SmokeTestResult? smoke,
        IReadOnlyList<string> mustTestBlocking)
    {
        ArgumentNullException.ThrowIfNull(mustTestBlocking);
        if (InProductionRefusal(status, version, inProduction) is { } refused)
        {
            return refused;
        }

        if (smoke != SmokeTestResult.PASS)
        {
            return new StepRefusal.SmokeNotPassed();
        }

        return mustTestBlocking.Count > 0 ? new StepRefusal.MustTestUnpassed(mustTestBlocking) : null;
    }

    /// <summary>Null when the keys the caller was shown are, as a set, those of the issues that have not passed.</summary>
    public static StepRefusal? ListRefusal(IReadOnlyCollection<string> shown, IReadOnlyCollection<IssueForTesting> issues)
    {
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(issues);
        return shown.ToHashSet(StringComparer.Ordinal)
            .SetEquals(issues.Where(issue => issue.State != IssueTestState.PASSED).Select(issue => issue.Key))
            ? null
            : new StepRefusal.Changed();
    }

    /// <summary>Whether a close moves an issue in this state to the next release: what still fails, or waits to be re-tested.</summary>
    public static bool Carries(IssueTestState state) => state is IssueTestState.FAILED or IssueTestState.RETEST;

    /// <summary>The unmet needs of the releases taking the step that the caller has not said to go on without.</summary>
    /// <param name="links">The needs with an end among the issues of those releases.</param>
    /// <param name="taking">The releases taking the step.</param>
    public static IReadOnlyList<NeedPair> UnacknowledgedNeeds(
        IReadOnlyList<Need> links, IReadOnlySet<Guid> taking, ReleaseStep step, IReadOnlyList<NeedPair?>? acknowledged)
    {
        ArgumentNullException.ThrowIfNull(links);
        var stage = step == ReleaseStep.Close ? NeedStage.CLOSED : NeedStage.PRODUCTION;
        return CutRules.Unacknowledged(
            links
                .Where(link => NeedCheck.UnmetAtStep(link.Needing.Side, link.Needed.Side, taking, stage))
                .Select(link => new NeedPair(link.Needing.Issue.IssueKey, link.Needed.Issue.IssueKey))
                .ToList(),
            acknowledged);
    }

    private static StepRefusal? StateRefusal(ReleaseStatus status, string version) => status switch
    {
        ReleaseStatus.OPEN => new StepRefusal.NotCut(),
        ReleaseStatus.CLOSED => new StepRefusal.Frozen(version),
        _ => null,
    };
}
