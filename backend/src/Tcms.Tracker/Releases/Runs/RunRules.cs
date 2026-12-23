using System.Diagnostics.CodeAnalysis;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;

namespace Tcms.Tracker.Releases.Runs;

/// <summary>Who runs, finishes and reports a runbook, when, and the shape of what they send (plan 045). Pure.</summary>
internal static class RunRules
{
    public const int MaxBuild = 100;
    public const int MaxEnvironment = 60;
    public const int MaxAssistant = 100;
    public const int MaxObserved = 4000;

    /// <summary>The most files one result holds.</summary>
    public const int MaxFiles = 10;

    public const int MaxAssumptions = 50;
    public const int MaxDeviations = 50;
    public const int MaxAssumptionText = 500;
    public const int MaxIssueNote = 4000;
    public const int MaxLeftBehind = 4000;

    /// <summary>A person, or their own assistant: not the in-app or the server one.</summary>
    public static bool IsTester(ApiTokenPrincipal? token) => token is null || token.Purpose == ApiTokenPurpose.Api;

    /// <summary>Why a release takes no run, or null for a <c>CUT</c> one.</summary>
    public static RunbookRunOutcome? StateRefusal(ReleaseStatus status, string version) => status switch
    {
        ReleaseStatus.OPEN => new RunbookRunOutcome.NotCut(),
        ReleaseStatus.CLOSED => new RunbookRunOutcome.Frozen(
            $"Release {version} is closed, so nothing more is run or reported in it."),
        _ => null,
    };

    /// <summary>
    /// Why a run takes nothing more from the caller, or null. Only its starter reports to it; then the release's state is
    /// judged before the run's, so a run a close abandoned reads as frozen.
    /// </summary>
    public static RunbookRunOutcome? ReportRefusal(
        bool isStarter, ReleaseStatus release, string version, RunbookRunStatus run)
    {
        if (!isStarter)
        {
            return new RunbookRunOutcome.NotStarter();
        }

        return StateRefusal(release, version)
            ?? (run == RunbookRunStatus.RUNNING ? null : new RunbookRunOutcome.RunFinished());
    }

    /// <summary>Whether a test runs in a release of <paramref name="releaseStack"/>: live, and for every stack or that one.</summary>
    public static bool RunsFor(DateTime? retiredAt, Guid? testStack, Guid releaseStack) =>
        retiredAt is null && (testStack is null || testStack == releaseStack);

    /// <summary>The start as it will be stored, its texts trimmed; or the members at fault.</summary>
    public static bool TryReadStart(
        RunStartBody? body,
        [NotNullWhen(true)] out RunStartContent? content,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        if (body?.Part is not >= 1)
        {
            errors.Add("part", "Send a part number of 1 or more.");
        }

        var build = Text(errors, "build", body?.Build, MaxBuild, "Say which build is under test.");
        var environment = Text(errors, "environment", body?.Environment, MaxEnvironment, "Name the environment.");
        var assistant = string.IsNullOrWhiteSpace(body?.Assistant) ? null : body.Assistant.Trim();
        if (assistant?.Length > MaxAssistant)
        {
            errors.Add("assistant", $"Keep the assistant's name to {MaxAssistant} characters or fewer.");
        }

        content = errors.IsEmpty
            ? new RunStartContent(body!.AreaId, body.Part.GetValueOrDefault(), build, environment, assistant)
            : null;
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }

    /// <summary>The result as it will be stored, its text trimmed and each draft once; or the members at fault.</summary>
    public static bool TryReadResult(
        RunResultBody? body,
        [NotNullWhen(true)] out RunResultContent? content,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        if (body?.Outcome is null)
        {
            errors.Add("outcome", "Send PASSED, FAILED or NOT_RUN.");
        }
        else if (body.Outcome == RunResultOutcome.NOT_RUN)
        {
            if (body.Checked is not null)
            {
                errors.Add("checked", "Nothing was checked in a test that was not run.");
            }
        }
        else if (body.Checked is null)
        {
            errors.Add("checked", "Say what you checked: the screen, or the API only.");
        }

        var observed = Text(
            errors, "observed", body?.Observed, MaxObserved, "Say what you saw, or why the test was not run.");
        var drafts = body?.DraftIds?.Distinct().ToList() ?? [];
        if (drafts.Count > MaxFiles)
        {
            errors.Add("draftIds", $"A result holds at most {MaxFiles} files.");
        }

        content = errors.IsEmpty
            ? new RunResultContent(body!.Outcome.GetValueOrDefault(), body.Checked, observed, drafts)
            : null;
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }

    /// <summary>
    /// The finish as it will be applied, texts trimmed and blank optional ones absent; or the members at fault. What an issue
    /// may be said to be depends on its sheet, which <see cref="RunOutcomeRules.Refusal"/> judges.
    /// </summary>
    public static bool TryReadFinish(
        RunFinishBody? body,
        [NotNullWhen(true)] out RunFinishContent? content,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        if (body is null)
        {
            errors.Add("body", "Send the finish, {} when the results say it all.");
        }

        var issues = ReadIssues(errors, body?.Issues ?? []);
        var assumptions = ReadAssumptions(errors, body?.Assumptions ?? []);
        var deviations = ReadDeviations(errors, body?.Deviations ?? []);
        var leftBehind = Optional(errors, "leftBehind", body?.LeftBehind, MaxLeftBehind);
        content = errors.IsEmpty ? new RunFinishContent(issues, assumptions, deviations, leftBehind) : null;
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }

    /// <summary>The correction as it will be stored, null when the assumption is confirmed as it stands.</summary>
    public static bool TryReadCorrection(
        RunAssumptionBody? body,
        out string? correction,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        if (body is null)
        {
            errors.Add("body", "Send the confirmation, {} when the assumption was right.");
        }

        correction = Optional(errors, "correction", body?.Correction, MaxAssumptionText);
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }

    private static List<KeyValuePair<string, NamedIssue>> ReadIssues(
        FieldErrors errors, IReadOnlyList<RunFinishIssueBody?> sent)
    {
        var issues = new List<KeyValuePair<string, NamedIssue>>(sent.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (issue, index) in sent.Select((issue, index) => (issue, index)))
        {
            var field = $"issues[{index}]";
            var key = issue?.Key?.Trim();
            if (string.IsNullOrEmpty(key))
            {
                errors.Add($"{field}.key", "Name the issue.");
                continue;
            }

            if (!seen.Add(key))
            {
                errors.Add($"{field}.key", "Name each issue once.");
            }

            var note = Optional(errors, $"{field}.note", issue!.Note, MaxIssueNote);
            issues.Add(new KeyValuePair<string, NamedIssue>(key, new NamedIssue(issue.Result, note)));
        }

        return issues;
    }

    private static List<AssumptionContent> ReadAssumptions(
        FieldErrors errors, IReadOnlyList<RunFinishAssumptionBody?> sent)
    {
        if (sent.Count > MaxAssumptions)
        {
            errors.Add("assumptions", $"A run records at most {MaxAssumptions} assumptions.");
        }

        return sent
            .Select((assumption, index) => new AssumptionContent(
                string.IsNullOrWhiteSpace(assumption?.IssueKey) ? null : assumption.IssueKey.Trim(),
                Text(errors, $"assumptions[{index}].question", assumption?.Question, MaxAssumptionText, "Say the question."),
                Text(errors, $"assumptions[{index}].assumed", assumption?.Assumed, MaxAssumptionText, "Say what you assumed."),
                string.IsNullOrWhiteSpace(assumption?.Answer) ? null : assumption.Answer.Trim()))
            .ToList();
    }

    private static List<RunDeviation> ReadDeviations(FieldErrors errors, IReadOnlyList<RunDeviationBody?> sent)
    {
        if (sent.Count > MaxDeviations)
        {
            errors.Add("deviations", $"A run records at most {MaxDeviations} deviations.");
        }

        return sent
            .Select((deviation, index) =>
            {
                var what = deviation?.What?.Trim() ?? string.Empty;
                var why = deviation?.Why?.Trim() ?? string.Empty;
                if (what.Length == 0)
                {
                    errors.Add($"deviations[{index}].what", "Say what differed.");
                }

                if (why.Length == 0)
                {
                    errors.Add($"deviations[{index}].why", "Say why.");
                }

                return new RunDeviation(what, why);
            })
            .ToList();
    }

    private static string? Optional(FieldErrors errors, string field, string? sent, int max)
    {
        var text = string.IsNullOrWhiteSpace(sent) ? null : sent.Trim();
        if (text?.Length > max)
        {
            errors.Add(field, $"Keep it to {max} characters or fewer.");
        }

        return text;
    }

    private static string Text(FieldErrors errors, string field, string? sent, int max, string missing)
    {
        var text = sent?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            errors.Add(field, missing);
        }
        else if (text.Length > max)
        {
            errors.Add(field, $"Keep it to {max} characters or fewer.");
        }

        return text;
    }
}
