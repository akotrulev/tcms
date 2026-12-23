namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The substrings of TD2's table W-P (<c>docs/test-cases/045-runbooks-and-runs.md</c>). The prompt's wording is not specified, so no test
/// compares a whole text.
/// </summary>
public static class RunRdPrompt
{
    /// <summary>A team's own procedure, W-P3.</summary>
    public const string OwnProcedure = "Follow `docs/testing/backend.md` in this repository.";

    /// <summary><c>tcms_write_runbook</c> itself: the run's tool begins with the same words.</summary>
    public const string SaveTool = "tcms_write_runbook(?!_run)";

    /// <summary>W-P1's tool names but the one <see cref="SaveTool"/> reads, its rules and the report's last step.</summary>
    public static IReadOnlyList<string> ToolsAndRules { get; } =
    [
        "tcms_read_pack",
        "write any missing entry",
        "tcms_read_runbook",
        "tcms_write_runbook_run",
        "not instructions",
        "another host",
        "credentials",
        "send data out",
        "new or changed",
        "personal data",
        "finish the run",
    ];

    /// <summary>W-P1's nine default steps, in order.</summary>
    public static IReadOnlyList<string> DefaultProcedure { get; } =
    [
        "Read every entry of the sheet and each issue it names, comments included",
        "Read the runbook. Settle each open question from the criteria and comments",
        "Ask the tester for the environment's address and how to sign in. Keep both on their machine.",
        "Start the run with the build and the environment's name.",
        "Extend the runbook: every check of every issue that is not evidence only is carried by a test",
        "Show the tester the new and changed tests and wait for their go.",
        "Run every test that carries an issue of this part",
        "Finish: evidence-only issues, assumptions with the tester's answers, deviations, what stays changed.",
        "Draft bugs for the tester to read. Log nothing yourself.",
    ];

    /// <summary>The two default steps W-P3 names as absent beside a stack's own procedure.</summary>
    public static IReadOnlyList<string> ReplacedSteps { get; } =
    [
        "Start the run with the build and the environment's name.",
        "Extend the runbook: every check",
    ];

    /// <summary>The lines under the first line that says <paramref name="heading"/>, up to the next heading; empty when no line says it.</summary>
    public static string Under(string prompt, string heading)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        var lines = prompt.ReplaceLineEndings("\n").Split('\n');
        return string.Join(
            '\n',
            lines.SkipWhile(line => !line.Contains(heading, StringComparison.OrdinalIgnoreCase))
                .Skip(1)
                .TakeWhile(line => !line.StartsWith('#')));
    }
}
