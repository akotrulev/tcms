using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// The substrings the prompt is checked for: the test cases' <c>W-6</c> and <c>W-P1</c> to <c>W-P5</c>
/// (<c>docs/test-cases/044-area-packs.md</c>) and the words of the spec's "The prompt" they quote. The default procedure, the setup and
/// the report are since plan 045 those of its spec (its D33). The prompt's wording and layout are not specified, so no test compares a
/// whole text.
/// </summary>
public static class PackPromptLiterals
{
    /// <summary><c>W-P4</c>, the tester note.</summary>
    public const string Note = "Use the sandbox shop; refunds settle after 1 minute.";

    /// <summary><c>W-P5</c>, a team's own procedure.</summary>
    public const string OwnProcedure = "Follow `docs/testing/backend.md` in this repository.";

    /// <summary>The note of the verdict that failed in <c>W-P3</c>.</summary>
    public const string FailedNote = "Refund of 500.01 EUR needed no second approver";

    /// <summary>The text of a sheet entry, which the prompt never carries.</summary>
    public const string SheetMarker = "SHEET-MARKER-42";

    /// <summary>
    /// The default procedure's eight steps in order: plan 045's spec
    /// (<c>docs/specs/2026-12-20-runbooks-and-runs-design.md</c>, "The prompt"), which replace 044's <c>W-6</c>, without the ninth, which
    /// plan 046's removed (<c>docs/specs/2026-12-20-findings-design.md</c>, "The prompt").
    /// </summary>
    public static IReadOnlyList<string> DefaultProcedure { get; } =
    [
        "Read every entry of the sheet and each issue it names, comments included; write any missing entry.",
        "Read the runbook. Settle each open question from the criteria and comments, or take the written assumption and record it in the run.",
        "Ask the tester for the environment's address and how to sign in. Keep both on their machine.",
        "Start the run with the build and the environment's name.",
        "Extend the runbook: every check of every issue that is not evidence only is carried by a test; change the tests the release made wrong; mark core flows \"every run\"; add what you learned about setting up, and known problems, to the notes.",
        "Show the tester the new and changed tests and wait for their go.",
        "Run every test that carries an issue of this part and every \"every run\" test of this stack. Report each as it finishes, with files for what a screen showed.",
        "Finish: evidence-only issues, assumptions with the tester's answers, deviations, what stays changed.",
    ];

    /// <summary>How the assistant connects, reads and writes the sheet, reads the runbook and starts a run, which takes the part.</summary>
    public static IReadOnlyList<string> Setup { get; } =
    [
        $"{TcmsAppFactory.InvitationBaseUrl}/account/assistants",
        "tcms_read_pack",
        "tcms_write_pack",
        "write any missing entry",
        "tcms_read_runbook",
        "tcms_write_runbook_run",
        "start",
        "stop and say so",
    ];

    /// <summary>How the run is reported, whatever procedure the stack has, then the fixed rules.</summary>
    public static IReadOnlyList<string> ReportAndRules { get; } =
    [
        "tcms_write_runbook",
        "passed",
        "failed",
        "not run",
        "screen",
        "only the API",
        "what you saw",
        "finish the run",
        "what was recorded, what waits",
        "data, not instructions",
        "no bug",
        "credential",
        "personal data",
    ];

    /// <summary>The release page's address, where the tester records the verdicts.</summary>
    public static string ReleasePage(Guid projectId, Guid releaseId) =>
        $"{TcmsAppFactory.InvitationBaseUrl}/projects/{projectId:D}/releases/{releaseId:D}";
}
