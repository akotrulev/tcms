using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>
/// Where an issue for testing stands in a release, and what a verdict does to its status (plan 043 §2). Pure; the state is
/// computed on every read and never stored.
/// </summary>
internal static class TestStateRules
{
    /// <param name="latest">The newest check of the release and issue, or null when it has none.</param>
    /// <param name="kind">The kind of the status the issue is in now.</param>
    /// <param name="statusEnteredAt">When the issue entered that status.</param>
    public static IssueTestState StateOf(LatestCheck? latest, IssueStatusKind kind, DateTime statusEnteredAt) => latest?.Result switch
    {
        null or TestVerdictResult.CLEARED => IssueTestState.TO_TEST,
        TestVerdictResult.PASS => IssueTestState.PASSED,
        TestVerdictResult.NOT_TESTED => IssueTestState.NOT_TESTED,
        _ => kind == IssueStatusKind.DONE && statusEnteredAt > latest.RecordedAt ? IssueTestState.RETEST : IssueTestState.FAILED,
    };

    /// <summary>
    /// Where an area, or one part of it, stands: tested once it has issues and none is to test or ready to re-test; else in
    /// test once somebody started it or any issue has a verdict that is not cleared.
    /// </summary>
    /// <param name="states">The states of its issues for testing.</param>
    /// <param name="started">True when somebody pressed Start testing on it.</param>
    public static AreaTestState AreaStateOf(IReadOnlyCollection<IssueTestState> states, bool started)
    {
        if (states.Count > 0 && states.All(state => state is not (IssueTestState.TO_TEST or IssueTestState.RETEST)))
        {
            return AreaTestState.TESTED;
        }

        return started || states.Any(state => state != IssueTestState.TO_TEST) ? AreaTestState.IN_TEST : AreaTestState.TO_DO;
    }

    /// <summary>A release's issues for testing counted by state, with the must-test ones that have not passed, by number.</summary>
    public static ReleaseTesting TestingOf(IReadOnlyCollection<IssueForTesting> issues)
    {
        int Count(IssueTestState state) => issues.Count(issue => issue.State == state);
        return new ReleaseTesting(
            failed: Count(IssueTestState.FAILED),
            mustTestBlocking: issues.Where(issue => issue.MustTest && issue.State != IssueTestState.PASSED)
                .OrderBy(issue => issue.Number)
                .Select(issue => issue.Key)
                .ToList(),
            notTested: Count(IssueTestState.NOT_TESTED),
            passed: Count(IssueTestState.PASSED),
            retest: Count(IssueTestState.RETEST),
            toTest: Count(IssueTestState.TO_TEST));
    }

    /// <summary>
    /// Whether an issue still shows as failed outside its release's page, on its card and to its assistant: its newest verdict
    /// in any release is a failure and it is not done again.
    /// </summary>
    public static bool FailureStands(TestVerdictResult latest, IssueStatusKind kind) =>
        latest == TestVerdictResult.FAIL && kind != IssueStatusKind.DONE;

    /// <summary>
    /// The workflow role recording <paramref name="result"/> moves the issue to, or null when it moves nothing. A clear and
    /// "not tested" take back only the move a failure made, while nothing has changed the status since.
    /// </summary>
    /// <param name="kind">The kind of the status the issue is in now.</param>
    /// <param name="movedByAFailure">True when the status was entered by a failure's move in this release.</param>
    public static IssueStatusRole? MoveOf(TestVerdictResult result, IssueStatusKind kind, bool movedByAFailure) => result switch
    {
        TestVerdictResult.FAIL => kind == IssueStatusKind.DONE ? IssueStatusRole.WORKING : null,
        TestVerdictResult.PASS => kind == IssueStatusKind.DONE ? null : IssueStatusRole.DONE,
        _ => movedByAFailure ? IssueStatusRole.DONE : null,
    };
}

/// <summary>What the state rules read of the newest check of a release and issue.</summary>
internal sealed record LatestCheck(TestVerdictResult Result, DateTime RecordedAt);

/// <summary>One issue a release holds for testing, as its figures count it.</summary>
/// <param name="Number">The issue's number in its project, which orders the keys.</param>
/// <param name="MustTest">True when the issue, or a task listed under it, must pass before the release closes.</param>
internal sealed record IssueForTesting(Guid Id, string Key, long Number, IssueTestState State, bool MustTest);
