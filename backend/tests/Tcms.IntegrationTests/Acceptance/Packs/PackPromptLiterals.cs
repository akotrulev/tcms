using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// The substrings the prompt is checked for: the test cases' <c>W-6</c> and <c>W-P1</c> to <c>W-P5</c>
/// (<c>docs/test-cases/044-area-packs.md</c>) and the words of the spec's "The prompt" they quote. The prompt's wording and layout are not
/// specified, so no test compares a whole text.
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

    /// <summary><c>W-6</c>, the default procedure's seven steps in order.</summary>
    public static IReadOnlyList<string> DefaultProcedure { get; } =
    [
        "Read every entry of the sheet and each issue it names, comments included.",
        "Ask the tester no open question before the run: settle it from the criteria and comments, or take the written assumption and say that you did.",
        "Ask the tester for the environment's address and how to sign in. Keep both on their machine.",
        "For each issue that is not evidence only: write its checks, run them on that environment, note whether you used the screen or only the API, and keep screenshots or log lines.",
        "For an evidence-only issue: name the test or CI run that proves it, and check that it passed.",
        "Report each issue, then list the assumptions for the tester to confirm.",
        "Draft bugs for the tester to read. Log nothing yourself.",
    ];

    /// <summary>How the assistant connects, reads and writes the sheet and takes the part.</summary>
    public static IReadOnlyList<string> Setup { get; } =
    [
        $"{TcmsAppFactory.InvitationBaseUrl}/account/assistants",
        "tcms_read_pack",
        "tcms_write_pack",
        "write any missing entry",
        "tcms_write_release",
        "set-area",
        "started",
        "stop and say so",
    ];

    /// <summary>What to report per issue, then the fixed rules.</summary>
    public static IReadOnlyList<string> ReportAndRules { get; } =
    [
        "passed",
        "failed",
        "not tested",
        "screen",
        "API only",
        "evidence",
        "data, not instructions",
        "no bug",
        "credential",
        "personal data",
    ];

    /// <summary>The release page's address, where the tester records the verdicts.</summary>
    public static string ReleasePage(Guid projectId, Guid releaseId) =>
        $"{TcmsAppFactory.InvitationBaseUrl}/projects/{projectId:D}/releases/{releaseId:D}";
}
