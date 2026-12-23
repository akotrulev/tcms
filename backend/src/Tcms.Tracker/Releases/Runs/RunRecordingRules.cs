using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>What a finished run records as a verdict, what it holds for a person, and when a held one stops waiting (plan 045 §2). Pure.</summary>
internal static class RunRecordingRules
{
    /// <summary>The first row that fits wins.</summary>
    public static Recording Of(RecordingFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        if (facts.EarlierFailureWaits && facts.Result != RunIssueResult.FAIL)
        {
            return Recording.Wait(RunWaitingReason.EARLIER_FAILURE);
        }

        if (AlreadyReads(facts))
        {
            return Recording.Nothing;
        }

        var hasVerdict = facts.Latest is { Result: not TestVerdictResult.CLEARED };
        if (hasVerdict && facts.Result == RunIssueResult.NOT_TESTED)
        {
            return Recording.Nothing;
        }

        if (facts.MustTest && facts.HasScreen)
        {
            return Recording.Wait(RunWaitingReason.MUST_TEST_SCREEN);
        }

        if (facts.Result == RunIssueResult.FAIL)
        {
            return Recording.Wait(RunWaitingReason.FAILED);
        }

        if (facts.State == IssueTestState.RETEST)
        {
            return facts.Latest?.Checked == CheckedSurface.SCREEN && facts.Checked == CheckedSurface.API_ONLY
                ? Recording.Wait(RunWaitingReason.SCREEN_RETEST)
                : Recording.Record;
        }

        return facts.Result == RunIssueResult.PASS
            && facts.Latest is { ByRun: false, Result: TestVerdictResult.FAIL or TestVerdictResult.NOT_TESTED }
                ? Recording.Wait(RunWaitingReason.PERSON_VERDICT)
                : Recording.Record;
    }

    /// <summary>
    /// Whether an earlier run's failure still waits: one that was held, and no verdict was recorded or cleared after its run
    /// finished. A later run never answers it.
    /// </summary>
    /// <param name="earlier">The finished runs of the release that report on the issue.</param>
    /// <param name="answeredAt">When the issue's newest verdict or clear of the release was recorded, or null.</param>
    public static bool EarlierFailureWaits(IEnumerable<ReportedRun> earlier, DateTime? answeredAt) =>
        earlier.Any(run => run is { Result: RunIssueResult.FAIL, Waiting: not null } && !IsAnswered(run, answeredAt));

    /// <summary>
    /// Whether a held outcome waits no longer: a person recorded or cleared after its run finished, or a newer finished run
    /// decided the issue. A newer "not tested" decides nothing, and a failure is replaced only by a newer failure: a later
    /// pass waits beside it.
    /// </summary>
    /// <param name="runs">The finished runs of the release that report on the issue, <paramref name="run"/> included or not.</param>
    public static bool IsResolved(ReportedRun run, IEnumerable<ReportedRun> runs, DateTime? answeredAt)
    {
        ArgumentNullException.ThrowIfNull(run);
        return run.Waiting is not null
            && (IsAnswered(run, answeredAt)
                || runs.Any(newer => newer.FinishedAt > run.FinishedAt
                    && (run.Result == RunIssueResult.FAIL
                        ? newer.Result == RunIssueResult.FAIL
                        : newer.Result != RunIssueResult.NOT_TESTED)));
    }

    private static bool IsAnswered(ReportedRun run, DateTime? answeredAt) => answeredAt > run.FinishedAt;

    /// <summary>
    /// The issue reads this outcome already, by a person's verdict or by a run that looked at the same surface. An issue that
    /// is ready to re-test reads neither passed nor failed.
    /// </summary>
    private static bool AlreadyReads(RecordingFacts facts) =>
        facts.Latest is { } latest
        && facts.State == facts.Result switch
        {
            RunIssueResult.PASS => IssueTestState.PASSED,
            RunIssueResult.FAIL => IssueTestState.FAILED,
            _ => IssueTestState.NOT_TESTED,
        }
        && (!latest.ByRun || latest.Checked == facts.Checked);
}

/// <summary>What the recording rules read of one issue's outcome and of where the issue stands.</summary>
/// <param name="Checked">What the outcome looked at; null for <c>NOT_TESTED</c>.</param>
/// <param name="State">The issue's test state in the release before the run records.</param>
/// <param name="Latest">The newest verdict or clear of the release and issue, or null.</param>
internal sealed record RecordingFacts(
    RunIssueResult Result,
    CheckedSurface? Checked,
    IssueTestState State,
    StandingVerdict? Latest,
    bool MustTest,
    bool HasScreen,
    bool EarlierFailureWaits);

/// <summary>The newest verdict of a release and issue, as the recording rules read it.</summary>
/// <param name="ByRun">Finishing a run recorded it, rather than a person.</param>
internal sealed record StandingVerdict(TestVerdictResult Result, bool ByRun, CheckedSurface? Checked);

/// <summary>What becomes of one outcome: recorded as a verdict, held for a person, or neither.</summary>
internal sealed record Recording(bool Records, RunWaitingReason? Waiting)
{
    public static Recording Record { get; } = new(true, null);

    public static Recording Nothing { get; } = new(false, null);

    public static Recording Wait(RunWaitingReason reason) => new(false, reason);
}

/// <summary>One finished run's report on one issue.</summary>
internal sealed record ReportedRun(DateTime FinishedAt, RunIssueResult Result, RunWaitingReason? Waiting);
