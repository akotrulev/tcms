using Tcms.Http.Contract;

namespace Tcms.Tracker.UnitTests.Releases.Packs;

/// <summary>The wire records these tests read, with only what they ask about set.</summary>
internal static class PackViews
{
    public static readonly Guid Payments = new("01900000-0000-7000-8000-0000000000a1");

    private static readonly DateTimeOffset At = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    public static readonly UserRef Nora = new(null, "Nora", "nora@acme.test", new Guid("01900000-0000-7000-8000-0000000000b1"));

    public static TestVerdictSummary Verdict() =>
        new(false, CheckedSurface.SCREEN, 0, null, null, Guid.Empty, "Total is wrong", At, Nora, Guid.Empty, TestVerdictResult.FAIL, null, null, "Backend", "2.4.0");

    public static ReleaseIssue Listed(
        string key = "PAY-1", Guid? areaId = null, int part = 1, bool mustTest = false, bool taskMustTest = false) =>
        new(
            areaId, null, null, new CaseCounts(0, [], 0, 0, 0, 0, 0, 0), [], key, null, mustTest, [], part, default, null, null, false,
            new IssueStatusRef(Guid.Empty, IssueStatusKind.DONE, "Done", 1, null), [], null,
            [new Tasks("PAY-9", taskMustTest, [], "Refund endpoint", new IssueTypeRef(true, Guid.Empty, IssueLevel.TASK, "Sub-task"))],
            IssueTestState.TO_TEST, "Refund a card payment", new IssueTypeRef(true, Guid.Empty, IssueLevel.STORY, "Story"), null);

    public static PackEntry Entry(bool evidenceOnly) =>
        new(false, "Open the list.", false, null, evidenceOnly, false, 0, false, [], false, At, Nora);

    public static PackIssue Issue(PackEntry? entry) =>
        new([], entry, null, "PAY-1", false, [], null, IssueTestState.TO_TEST, "Refund a card payment");

    public static ReleasePack Pack() =>
        new(null, null, false, [], null, null, 1, 1, Guid.Empty, "Backend", AreaTestState.TO_DO, "2.4.0");

    public static ReleaseContents Contents(IReadOnlyList<ReleaseIssue> issues, IReadOnlyList<ReleaseArea> areas) =>
        new(
            9, [new IssueSortingValue(Payments, "Payments")], [], [], null, null, At, Nora, issues, 0, null, null, areas, Guid.Empty,
            null, Guid.Empty, "Backend", ReleaseStatus.CUT, new ReleaseTesting(0, [], 0, 0, 0, 0), "2.4.0", 0);

    public static ReleaseArea Area(Guid? areaId, int part) =>
        new(areaId, null, null, part, 0, false, 1, 0, null, AreaTestState.TO_DO);
}
