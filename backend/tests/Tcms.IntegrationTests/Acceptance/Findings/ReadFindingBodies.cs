using Tcms.IntegrationTests.Acceptance.Runbooks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// The reports of TD2's findings (<c>docs/test-cases/046-findings.md</c>, <c>F1</c> to <c>F4</c>) and the bodies of logging and closing
/// them, member by member: a member that is not given is left off the wire.
/// </summary>
public static class ReadFindingBodies
{
    public const string Observed = "The refund is sent at once; no second approver is asked.";

    public const string F1Title = "Refund above the limit asks no second approver";

    public const string F2Title = "A refund of 0.00 EUR is accepted";

    public const string F3Title = "The footer shows last year";

    public const string F4Title = "Split payment refund total is wrong";

    public const string F4Steps = "1. Refund a split payment of 90.00 EUR.";

    public const string F4Expected = "The total reads 90.00 EUR.";

    public const string F4Actual = "The total reads 45.00 EUR.";

    /// <summary>A run of part 1 on TD2's build and environment.</summary>
    public static CaseBody Start(Guid areaId) =>
        RunStartBodies.Start(areaId, 1).With("build", "2.4.0+318").With("environment", "stage");

    /// <summary><c>F1</c>: a complete bug found in <paramref name="storyKey"/>, with a reason instead of a file.</summary>
    public static CaseBody F1(string storyKey) => F1WithoutEvidence(storyKey).With("noFileReason", "Seen on screen.");

    /// <summary><c>F1</c> as TD2 has it: its evidence is the files of the failed result of <paramref name="testId"/>.</summary>
    public static CaseBody F1Citing(string storyKey, Guid testId) => F1WithoutEvidence(storyKey).With("testId", testId);

    /// <summary><c>F2</c>: a complete question.</summary>
    public static CaseBody F2(string storyKey) =>
        Report(F2Title, "QUESTION", "MEDIUM")
            .With("steps", "1. Refund 0.00 EUR on PAY-881.")
            .With("actual", "The refund is accepted.")
            .With("account", "tester.anna, payment PAY-881")
            .With("noFileReason", "The API answers 200 with an empty body.")
            .With("foundInKey", storyKey);

    /// <summary><c>F3</c>: a complete bug found in <paramref name="foundInKey"/>, or in no issue.</summary>
    public static CaseBody F3(string? foundInKey = null)
    {
        var report = Report(F3Title, "BUG", "LOW")
            .With("steps", "1. Sign in as tester.anna.\n2. Open the refunds page and scroll to the foot.")
            .With("expected", "The footer shows the year 2026.")
            .With("decidedBy", "Brand rules, section Footer")
            .With("actual", "The footer shows the year 2025.")
            .With("account", "tester.anna")
            .With("noFileReason", "Seen on screen; the run keeps no screenshot.");
        return foundInKey is null ? report : report.With("foundInKey", foundInKey);
    }

    /// <summary><c>F4</c>: the bug <paramref name="bugKey"/> still fails.</summary>
    public static CaseBody F4(string bugKey) =>
        Report(F4Title, "BUG", "MEDIUM")
            .With("steps", F4Steps)
            .With("expected", F4Expected)
            .With("decidedBy", bugKey)
            .With("actual", F4Actual)
            .With("account", "tester.anna, payment PAY-902")
            .With("noFileReason", "Seen on screen.")
            .With("foundInKey", bugKey)
            .With("stillFails", true);

    public static CaseBody NewBug(int rowVersion) => new CaseBody().With("rowVersion", rowVersion).With("outcome", "NEW_BUG");

    public static CaseBody StillFails(int rowVersion) =>
        new CaseBody().With("rowVersion", rowVersion).With("outcome", "RETURNED").With("checked", "SCREEN");

    public static CaseBody Close(string reason, int rowVersion, string note) =>
        new CaseBody().With("rowVersion", rowVersion).With("reason", reason).With("note", note);

    private static CaseBody F1WithoutEvidence(string storyKey) =>
        Report(F1Title, "BUG", "HIGH")
            .With("steps", "1. Sign in as tester.anna and open payment PAY-881.\n2. Refund 512.00 EUR.\n3. Press Confirm.")
            .With("expected", "A refund above 500.00 EUR asks for a second approver before it is sent.")
            .With("decidedBy", $"{storyKey} acceptance criterion 1")
            .With("actual", Observed)
            .With("account", "tester.anna, payment PAY-881")
            .With("foundInKey", storyKey);

    private static CaseBody Report(string title, string kind, string severity) =>
        new CaseBody().With("title", title).With("kind", kind).With("severity", severity);
}
