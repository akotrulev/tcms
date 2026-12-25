using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Cases;
using CaseTotals = Tcms.Http.Contract.Cases;

namespace Tcms.Tracker.Releases.Proof;

/// <summary>One counted issue, as much of it as its release's verdict and totals are computed from.</summary>
/// <param name="Built">The issue is in the release, not only targeting it.</param>
/// <param name="Outcomes">The outcome for the release of each linked case.</param>
internal sealed record ProofFacts(bool Built, bool Blocked, ProofState State, IReadOnlyList<ReleaseCaseOutcome> Outcomes);

/// <summary>What the linked cases prove of an issue and of a release (plan 051 spec, "The rules → Proof"). Pure.</summary>
internal static class ProofRules
{
    /// <summary>A case still needs running until it has passed for the release since the issue's last change.</summary>
    public static bool IsToRun(ReleaseCaseOutcome outcome) => outcome != ReleaseCaseOutcome.PASSED;

    /// <summary>
    /// The run that goes on with an issue's testing: the first of the runs, which come newest first, holding every case still
    /// to run; with none left to run, every linked case, so that a proven issue being run again can still be continued. Null
    /// when no run does or there is no case.
    /// </summary>
    public static UnfinishedRun? OpenRunOf(
        IEnumerable<UnfinishedRun> runs, IReadOnlyCollection<(Guid CaseId, ReleaseCaseOutcome Outcome)> cases)
    {
        var toRun = cases.Where(item => IsToRun(item.Outcome)).Select(item => item.CaseId).ToList();
        return CaseResultRules.HoldingAll(runs, toRun.Count > 0 ? toRun : cases.Select(item => item.CaseId).ToList());
    }

    /// <summary>
    /// The instant an issue last entered a done status. One done now: when it entered the status it is in. One reopened since:
    /// the latest of its moves into a done status; the first done instant its row keeps stands when the history names none
    /// (a move into a status renamed or removed since). Null for an issue never done.
    /// </summary>
    /// <param name="movesIntoDone">When the issue's history says it moved into a status that is now of kind <c>DONE</c>, in any order.</param>
    public static DateTime? LastDoneAtOf(
        IssueStatusKind kind, DateTime statusEnteredAt, DateTime? firstDoneAt, IEnumerable<DateTime> movesIntoDone) =>
        kind == IssueStatusKind.DONE ? statusEnteredAt
        : firstDoneAt is { } first ? movesIntoDone.Append(first).Max()
        : null;

    public static ProofState StateOf(bool built, IReadOnlyCollection<ReleaseCaseOutcome> outcomes)
    {
        if (outcomes.Count == 0)
        {
            return ProofState.NO_CASES;
        }

        if (outcomes.Contains(ReleaseCaseOutcome.FAILED))
        {
            return ProofState.FAILING;
        }

        return built && outcomes.All(outcome => outcome == ReleaseCaseOutcome.PASSED) ? ProofState.PROVEN : ProofState.TO_TEST;
    }

    /// <summary>An issue with no case does not stand in the way of <c>READY</c>.</summary>
    public static ProofVerdict VerdictOf(IReadOnlyCollection<ProofFacts> issues)
    {
        var tested = issues.SelectMany(issue => issue.Outcomes).Any(outcome => outcome
            is ReleaseCaseOutcome.PASSED or ReleaseCaseOutcome.FAILED or ReleaseCaseOutcome.BLOCKED_OR_SKIPPED);
        if (!tested)
        {
            return ProofVerdict.NOT_TESTED;
        }

        return issues.All(issue => issue.Built && !issue.Blocked && issue.State is ProofState.PROVEN or ProofState.NO_CASES)
            ? ProofVerdict.READY
            : ProofVerdict.NOT_READY;
    }

    /// <summary>A case linked to two counted issues is counted under each: its outcome can differ between them.</summary>
    public static ProofTotals TotalsOf(IReadOnlyCollection<ProofFacts> issues)
    {
        var outcomes = issues.SelectMany(issue => issue.Outcomes).ToList();
        int Cases(ReleaseCaseOutcome outcome) => outcomes.Count(item => item == outcome);
        int Issues(ProofState state) => issues.Count(issue => issue.State == state);
        return new ProofTotals(
            blocked: issues.Count(issue => issue.Blocked),
            built: issues.Count(issue => issue.Built),
            cases: new CaseTotals(
                blockedOrSkipped: Cases(ReleaseCaseOutcome.BLOCKED_OR_SKIPPED),
                failed: Cases(ReleaseCaseOutcome.FAILED),
                notRun: Cases(ReleaseCaseOutcome.NOT_RUN),
                passed: Cases(ReleaseCaseOutcome.PASSED),
                stale: Cases(ReleaseCaseOutcome.STALE),
                total: outcomes.Count),
            failing: Issues(ProofState.FAILING),
            issues: issues.Count,
            noCases: Issues(ProofState.NO_CASES),
            proven: Issues(ProofState.PROVEN),
            toTest: Issues(ProofState.TO_TEST));
    }

    /// <summary>Where a state stands in the proof's list: what is wrong first, what is proven last.</summary>
    public static int RankOf(ProofState state) => state switch
    {
        ProofState.FAILING => 0,
        ProofState.TO_TEST => 1,
        ProofState.NO_CASES => 2,
        _ => 3,
    };

    /// <summary>The sum, only when there is a case and every one has an estimate: a part of it would read as the whole.</summary>
    public static int? EstimatedSecOf(IReadOnlyCollection<int?> estimates) =>
        estimates.Count > 0 && estimates.All(estimate => estimate is not null) ? estimates.Sum() : null;
}
