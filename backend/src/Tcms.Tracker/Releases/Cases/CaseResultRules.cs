using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Cases;

/// <summary>
/// Which result of a linked case counts for a release, how the case reads by it, and what the cases together say of the
/// issue (plan 047 §2). Pure.
/// </summary>
internal static class CaseResultRules
{
    /// <summary>
    /// Whether a run naming <paramref name="runStack"/> is of the release's stack: the name compared in any case, or no name
    /// while only one stack has the release's version.
    /// </summary>
    public static bool IsOfTheStack(string? runStack, string stackName, bool onlyStackWithTheVersion) =>
        runStack is null ? onlyStackWithTheVersion : string.Equals(runStack, stackName, StringComparison.OrdinalIgnoreCase);

    /// <summary>The newest of a case's results of this version that is of the release's stack, or null when none is.</summary>
    /// <param name="executions">Recorded executions of one case against the release's version, in any configuration.</param>
    public static CaseExecution? CountedOf(
        IEnumerable<CaseExecution> executions, string stackName, bool onlyStackWithTheVersion) =>
        executions
            .Where(execution => IsOfTheStack(execution.RunStack, stackName, onlyStackWithTheVersion))
            .OrderByDescending(execution => execution.ExecutedAt)
            .ThenByDescending(execution => execution.ExecutionId)
            .FirstOrDefault();

    /// <summary>The first of the runs, which come newest first, that holds every case; null when none does or there is no case.</summary>
    public static UnfinishedRun? HoldingAll(IEnumerable<UnfinishedRun> runs, IReadOnlyCollection<Guid> caseIds) =>
        caseIds.Count == 0 ? null : runs.FirstOrDefault(run => caseIds.All(run.CaseIds.Contains));

    /// <summary>
    /// The instant a result must not be older than: when a done issue entered its status, unless a verdict's own move is
    /// what put it there. Null cuts nothing off.
    /// </summary>
    /// <param name="verdictMoves">The status times the verdicts of this release gave this issue.</param>
    public static DateTime? CutOffOf(
        IssueStatusKind kind, DateTime statusEnteredAt, IEnumerable<DateTime> verdictMoves) =>
        kind == IssueStatusKind.DONE && !verdictMoves.Contains(statusEnteredAt) ? statusEnteredAt : null;

    public static ReleaseCaseOutcome OutcomeOf(CaseExecution? result, DateTime? cutOff)
    {
        if (result is null)
        {
            return ReleaseCaseOutcome.NOT_RUN;
        }

        if (result.ExecutedAt < cutOff)
        {
            return ReleaseCaseOutcome.STALE;
        }

        return KindOf(result) switch
        {
            StatusKind.PASSED => ReleaseCaseOutcome.PASSED,
            StatusKind.FAILED => ReleaseCaseOutcome.FAILED,
            StatusKind.BLOCKED or StatusKind.SKIPPED => ReleaseCaseOutcome.BLOCKED_OR_SKIPPED,
            _ => ReleaseCaseOutcome.NOT_RUN,
        };
    }

    /// <summary>The kind of the result's status, or null for a result that names none.</summary>
    public static StatusKind? KindOf(CaseExecution result) =>
        result.StatusKind is { } kind ? Enum.Parse<StatusKind>(kind) : null;

    /// <summary>What the outcomes say of an issue: nothing unless it is done, and a failure before anything else.</summary>
    public static ReleaseIssueCasesSuggestedResult? SuggestedOf(
        IssueStatusKind kind, IReadOnlyCollection<ReleaseCaseOutcome> outcomes)
    {
        if (kind != IssueStatusKind.DONE)
        {
            return null;
        }

        if (outcomes.Contains(ReleaseCaseOutcome.FAILED))
        {
            return ReleaseIssueCasesSuggestedResult.FAIL;
        }

        return outcomes.Count > 0 && outcomes.All(outcome => outcome == ReleaseCaseOutcome.PASSED)
            ? ReleaseIssueCasesSuggestedResult.PASS
            : null;
    }

    /// <summary>One issue's linked cases counted by outcome; the five counts add up to <c>linked</c>.</summary>
    /// <param name="cases">Each linked case with its outcome, in the order the ids are to be listed.</param>
    public static CaseCounts CountsOf(IReadOnlyList<(Guid CaseId, ReleaseCaseOutcome Outcome)> cases, int toReview)
    {
        int Count(ReleaseCaseOutcome outcome) => cases.Count(item => item.Outcome == outcome);
        return new CaseCounts(
            blockedOrSkipped: Count(ReleaseCaseOutcome.BLOCKED_OR_SKIPPED),
            caseIds: cases.Select(item => item.CaseId).ToList(),
            failed: Count(ReleaseCaseOutcome.FAILED),
            linked: cases.Count,
            notRun: Count(ReleaseCaseOutcome.NOT_RUN),
            passed: Count(ReleaseCaseOutcome.PASSED),
            stale: Count(ReleaseCaseOutcome.STALE),
            toReview: toReview);
    }
}

/// <summary>One recorded execution of a case against the release's version, with the run it was recorded in.</summary>
/// <param name="RunStack">The stack the run names, or null when it names none.</param>
/// <param name="StatusKind">The kind of the result's status, or null when it names none.</param>
internal sealed record CaseExecution(
    Guid CaseId,
    Guid ExecutionId,
    string? RunStack,
    string? StatusKind,
    DateTime ExecutedAt,
    Guid RunId,
    string RunKey,
    Guid? ExecutedBy)
{
    /// <summary>The build the run was made against.</summary>
    public string? Build { get; init; }
}

/// <summary>A run not yet finished, with those of the wanted cases it holds.</summary>
internal sealed record UnfinishedRun(Guid RunId, string RunKey, IReadOnlySet<Guid> CaseIds);
