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
