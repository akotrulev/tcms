using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Packs;
using Tcms.Tracker.Releases.Runbooks;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>What one finished run found for one counted issue of its part (plan 045 §2). Pure.</summary>
/// <remarks>A story's tasks count for the story: a test that carries one carries the story.</remarks>
internal static class RunOutcomeRules
{
    public const string NoSheet = "no sheet";

    /// <summary>
    /// The first case that fits wins: a failed test; an evidence-only issue's outcome as it was named; no sheet entry; any
    /// other issue the finish names, which reads "not tested"; every check carried by a passed test with no carrying test left
    /// out; else not tested.
    /// </summary>
    /// <param name="sheet">The issue's sheet entry, or null when it has none.</param>
    /// <param name="carrying">The run's results whose test carries the issue, in test order.</param>
    /// <param name="named">What the finish said of the issue, or null when it did not name it.</param>
    public static IssueOutcome Of(SheetFacts? sheet, IReadOnlyList<CarryingResult> carrying, NamedIssue? named)
    {
        var failed = carrying.Where(result => result.Outcome == RunResultOutcome.FAILED).ToList();
        if (failed.Count > 0)
        {
            return new IssueOutcome(RunIssueResult.FAIL, SurfaceOf(failed), null, []);
        }

        if (sheet is { EvidenceOnly: true })
        {
            return named?.Result is RunIssueResult.PASS or RunIssueResult.FAIL
                ? new IssueOutcome(named.Result.Value, CheckedSurface.EVIDENCE, named.Note, [])
                : NotTested(named?.Note, []);
        }

        return sheet is null ? NotTested(NoSheet, []) : ByCoverage(sheet, carrying, named);
    }

    /// <summary>
    /// False only for an issue whose entry says no screen shows it, or that is closed by evidence only, while no test of this
    /// run that carries it looked at one.
    /// </summary>
    public static bool HasScreen(SheetFacts? sheet, IReadOnlyList<CarryingResult> carrying) =>
        sheet is null
        || !(sheet.NoScreen || sheet.EvidenceOnly)
        || carrying.Any(result => result.Checked == RunSurface.SCREEN);

    /// <summary>The members at fault in what a finish says of an issue, or null. Only evidence gives an outcome by hand.</summary>
    public static (string Member, string Message)? Refusal(NamedIssue named, bool evidenceOnly)
    {
        ArgumentNullException.ThrowIfNull(named);
        if (named.Result is not (RunIssueResult.PASS or RunIssueResult.FAIL))
        {
            return null;
        }

        if (!evidenceOnly)
        {
            return ("result", "Only NOT_TESTED may be sent for an issue that is not closed by evidence only.");
        }

        return named.Note is null ? ("note", "Name the test or CI run that proves it.") : null;
    }

    /// <summary>
    /// The note of the verdict a run records. A "not tested" verdict has to say why, so one with no note of its own names what
    /// was not run.
    /// </summary>
    public static string? VerdictNoteOf(IssueOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (outcome.Note is not null || outcome.Result != RunIssueResult.NOT_TESTED)
        {
            return outcome.Note;
        }

        return outcome.NotRun.Count > 0
            ? PackRules.Cut($"Not run: {string.Join("; ", outcome.NotRun)}", TestVerdictRules.MaxNote)
            : "The run did not show that it passes.";
    }

    private static IssueOutcome ByCoverage(SheetFacts sheet, IReadOnlyList<CarryingResult> carrying, NamedIssue? named)
    {
        var passed = carrying.Where(result => result.Outcome == RunResultOutcome.PASSED).ToList();
        var uncovered = sheet.Checks
            .Where(check => !passed.Any(result => result.CheckIds.Contains(check.CheckId)))
            .Select(check => check.Text);
        var leftOut = carrying.Where(result => result.Outcome == RunResultOutcome.NOT_RUN).Select(result => result.TestKey);
        List<string> notRun = [.. uncovered, .. leftOut];
        return named is null && passed.Count > 0 && notRun.Count == 0
            ? new IssueOutcome(RunIssueResult.PASS, SurfaceOf(passed), null, [])
            : NotTested(named?.Note, notRun);
    }

    private static IssueOutcome NotTested(string? note, IReadOnlyList<string> notRun) =>
        new(RunIssueResult.NOT_TESTED, null, note, notRun);

    private static CheckedSurface SurfaceOf(IReadOnlyList<CarryingResult> deciding) =>
        deciding.Any(result => result.Checked == RunSurface.SCREEN) ? CheckedSurface.SCREEN : CheckedSurface.API_ONLY;
}

/// <summary>What the outcome rules read of an issue's sheet entry.</summary>
internal sealed record SheetFacts(IReadOnlyList<CheckLine> Checks, bool EvidenceOnly, bool NoScreen);

/// <summary>One result of the run whose test carries the issue.</summary>
/// <param name="Checked">Null for a test that was not run.</param>
/// <param name="CheckIds">The checks of the issue the test carries; none when it carries the issue as a whole.</param>
internal sealed record CarryingResult(
    string TestKey, RunResultOutcome Outcome, RunSurface? Checked, IReadOnlySet<string> CheckIds);

/// <summary>What a finish said of one issue, its note trimmed and a blank one absent.</summary>
internal sealed record NamedIssue(RunIssueResult? Result, string? Note);

/// <summary>One issue's outcome.</summary>
/// <param name="Checked">Null for <c>NOT_TESTED</c>.</param>
/// <param name="NotRun">The check lines and test keys not run, of a <c>NOT_TESTED</c> outcome.</param>
internal sealed record IssueOutcome(
    RunIssueResult Result, CheckedSurface? Checked, string? Note, IReadOnlyList<string> NotRun);
