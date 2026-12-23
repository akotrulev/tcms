using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// The reports of TD2's findings <c>F1</c> to <c>F4</c> (<c>docs/test-cases/046-findings.md</c>) and the bodies of the operations that
/// decide them, member by member: a member that is not given is left off the wire.
/// </summary>
public static class LogFindingBodies
{
    public const string Build = "2.4.0+318";

    public const string Environment = "stage";

    public const string Observed = "The refund is sent at once; no second approver is asked.";

    public const string F1Title = "Refund above the limit asks no second approver";

    public const string F3Title = "The footer shows last year";

    public const string F4Title = "Split payment refund total is wrong";

    public static CaseBody Start(Guid areaId) =>
        new CaseBody()
            .With("areaId", areaId)
            .With("part", 1)
            .With("build", Build)
            .With("environment", Environment)
            .With("assistant", "Claude Code");

    /// <summary><c>F1</c>: a bug found in <c>FI-12</c> that cites the failed test.</summary>
    public static CaseBody F1(string storyKey, Guid testId) =>
        Report(F1Title, "BUG", "HIGH")
            .With("steps", "1. Sign in as tester.anna and open payment PAY-881.\n2. Refund 512.00 EUR.\n3. Press Confirm.")
            .With("expected", "A refund above 500.00 EUR asks for a second approver before it is sent.")
            .With("decidedBy", $"{storyKey} acceptance criterion 1")
            .With("actual", Observed)
            .With("account", "tester.anna, payment PAY-881")
            .With("foundInKey", storyKey)
            .With("testId", testId);

    /// <summary><c>F2</c>: a question, complete.</summary>
    public static CaseBody F2(string storyKey) =>
        Report("A refund of 0.00 EUR is accepted", "QUESTION", "MEDIUM")
            .With("steps", "1. Refund 0.00 EUR on PAY-881.")
            .With("actual", "The refund is accepted.")
            .With("account", "tester.anna, payment PAY-881")
            .With("noFileReason", "The API answers 200 with an empty body.")
            .With("foundInKey", storyKey);

    /// <summary><c>F3</c>: a bug found in no issue, with no file.</summary>
    public static CaseBody F3() =>
        Report(F3Title, "BUG", "LOW")
            .With("steps", "1. Sign in as tester.anna.\n2. Open the refunds page and scroll to the foot.")
            .With("expected", "The footer shows the year 2026.")
            .With("decidedBy", "Brand rules, section Footer")
            .With("actual", "The footer shows the year 2025.")
            .With("account", "tester.anna")
            .With("noFileReason", "Seen on screen; the run keeps no screenshot.");

    /// <summary><c>F4</c>: the bug <c>FI-14</c> still fails.</summary>
    public static CaseBody F4(string bugKey) =>
        Report(F4Title, "BUG", "MEDIUM")
            .With("steps", "1. Refund a split payment of 90.00 EUR.")
            .With("expected", "The total reads 90.00 EUR.")
            .With("decidedBy", bugKey)
            .With("actual", "The total reads 45.00 EUR.")
            .With("account", "tester.anna, payment PAY-902")
            .With("noFileReason", "Seen on screen.")
            .With("foundInKey", bugKey)
            .With("stillFails", true);

    /// <summary>A complete bug with no file, found in <paramref name="foundInKey"/> or in no issue.</summary>
    public static CaseBody Bug(string title, string? foundInKey, string severity = "MEDIUM")
    {
        var report = Report(title, "BUG", severity)
            .With("steps", "1. Open the payment.")
            .With("expected", "The payment reads as it was made.")
            .With("decidedBy", "Payments guide, section Reading")
            .With("actual", "The payment reads otherwise.")
            .With("account", "tester.anna")
            .With("noFileReason", "Seen on screen.");
        return foundInKey is null ? report : report.With("foundInKey", foundInKey);
    }

    /// <summary>
    /// <c>updateFinding</c> replaces the report, so every member kept is sent again, the environment and build the run filled in on create
    /// included. A member a test drops it takes off the result.
    /// </summary>
    public static CaseBody Update(CaseBody report, int rowVersion)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.Copy()
            .Without("draftIds")
            .With("environment", Environment)
            .With("build", Build)
            .With("rowVersion", rowVersion);
    }

    public static CaseBody NewBug(int rowVersion, Guid? stackId = null, Guid? areaId = null)
    {
        var body = Log("NEW_BUG", rowVersion);
        if (stackId is not null)
        {
            body.With("stackId", stackId);
        }

        return areaId is null ? body : body.With("areaId", areaId);
    }

    public static CaseBody StillFails(int rowVersion, Guid? replaces = null)
    {
        var body = Log("RETURNED", rowVersion).With("checked", "SCREEN");
        return replaces is null ? body : body.With("replaces", replaces);
    }

    public static CaseBody Existing(int rowVersion, string issueKey) => Log("EXISTING", rowVersion).With("issueKey", issueKey);

    public static CaseBody Close(string reason, int rowVersion, string? note = null, Guid? duplicateOfId = null)
    {
        var body = new CaseBody().With("rowVersion", rowVersion).With("reason", reason);
        if (note is not null)
        {
            body.With("note", note);
        }

        return duplicateOfId is null ? body : body.With("duplicateOfId", duplicateOfId);
    }

    private static CaseBody Report(string title, string kind, string severity) =>
        new CaseBody().With("title", title).With("kind", kind).With("severity", severity);

    private static CaseBody Log(string outcome, int rowVersion) =>
        new CaseBody().With("rowVersion", rowVersion).With("outcome", outcome);
}
