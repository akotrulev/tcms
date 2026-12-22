using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>The tables of plan 043 §2: an issue's test state, and the status move a verdict calls for.</summary>
[TestFixture]
public sealed class TestStateRulesTests
{
    private static readonly DateTime Checked = new(2026, 12, 22, 9, 0, 0, DateTimeKind.Utc);

    private static IssueTestState State(TestVerdictResult? result, IssueStatusKind kind, int enteredMinutesAfterTheCheck) =>
        TestStateRules.StateOf(
            result is { } latest ? new LatestCheck(latest, Checked) : null, kind, Checked.AddMinutes(enteredMinutesAfterTheCheck));

    [TestCase(null, IssueStatusKind.DONE, 1, IssueTestState.TO_TEST)]
    [TestCase(null, IssueStatusKind.IN_PROGRESS, -1, IssueTestState.TO_TEST)]
    [TestCase(TestVerdictResult.CLEARED, IssueStatusKind.DONE, 1, IssueTestState.TO_TEST)]
    [TestCase(TestVerdictResult.CLEARED, IssueStatusKind.IN_PROGRESS, -1, IssueTestState.TO_TEST)]
    [TestCase(TestVerdictResult.PASS, IssueStatusKind.DONE, 1, IssueTestState.PASSED)]
    [TestCase(TestVerdictResult.PASS, IssueStatusKind.IN_PROGRESS, 1, IssueTestState.PASSED)]
    [TestCase(TestVerdictResult.NOT_TESTED, IssueStatusKind.DONE, 1, IssueTestState.NOT_TESTED)]
    [TestCase(TestVerdictResult.NOT_TESTED, IssueStatusKind.IN_PROGRESS, 1, IssueTestState.NOT_TESTED)]
    [TestCase(TestVerdictResult.FAIL, IssueStatusKind.IN_PROGRESS, 1, IssueTestState.FAILED)]
    [TestCase(TestVerdictResult.FAIL, IssueStatusKind.NOT_STARTED, -1, IssueTestState.FAILED)]
    [TestCase(TestVerdictResult.FAIL, IssueStatusKind.DONE, -1, IssueTestState.FAILED)]
    [TestCase(TestVerdictResult.FAIL, IssueStatusKind.DONE, 0, IssueTestState.FAILED)]
    [TestCase(TestVerdictResult.FAIL, IssueStatusKind.DONE, 1, IssueTestState.RETEST)]
    public void Should_ReadTheState_When_GivenTheLatestCheckAndTheStatus(
        TestVerdictResult? result, IssueStatusKind kind, int enteredMinutesAfterTheCheck, IssueTestState expected) =>
        Assert.That(State(result, kind, enteredMinutesAfterTheCheck), Is.EqualTo(expected));

    [TestCase(TestVerdictResult.FAIL, IssueStatusKind.DONE, false, IssueStatusRole.WORKING)]
    [TestCase(TestVerdictResult.FAIL, IssueStatusKind.IN_PROGRESS, false, null)]
    [TestCase(TestVerdictResult.FAIL, IssueStatusKind.IN_PROGRESS, true, null)]
    [TestCase(TestVerdictResult.PASS, IssueStatusKind.IN_PROGRESS, false, IssueStatusRole.DONE)]
    [TestCase(TestVerdictResult.PASS, IssueStatusKind.NOT_STARTED, false, IssueStatusRole.DONE)]
    [TestCase(TestVerdictResult.PASS, IssueStatusKind.DONE, false, null)]
    [TestCase(TestVerdictResult.NOT_TESTED, IssueStatusKind.IN_PROGRESS, true, IssueStatusRole.DONE)]
    [TestCase(TestVerdictResult.NOT_TESTED, IssueStatusKind.IN_PROGRESS, false, null)]
    [TestCase(TestVerdictResult.CLEARED, IssueStatusKind.IN_PROGRESS, true, IssueStatusRole.DONE)]
    [TestCase(TestVerdictResult.CLEARED, IssueStatusKind.IN_PROGRESS, false, null)]
    public void Should_NameTheRoleToMoveTo_When_AVerdictIsRecorded(
        TestVerdictResult result, IssueStatusKind kind, bool movedByAFailure, IssueStatusRole? expected) =>
        Assert.That(TestStateRules.MoveOf(result, kind, movedByAFailure), Is.EqualTo(expected));
}
