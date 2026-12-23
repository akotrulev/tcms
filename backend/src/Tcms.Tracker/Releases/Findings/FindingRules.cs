using System.Diagnostics.CodeAnalysis;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tracker.Persistence;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>When a finding is complete, who writes it and when, and the shape of what they send (plan 046). Pure.</summary>
internal static class FindingRules
{
    public const int MaxTitle = 200;
    public const int MaxSteps = 10_000;
    public const int MaxActual = 10_000;
    public const int MaxExpected = 4000;
    public const int MaxDecidedBy = 2000;
    public const int MaxEnvironment = 60;
    public const int MaxBuild = 100;
    public const int MaxAccount = 500;
    public const int MaxNoFileReason = 500;
    public const int MaxNote = 10_000;

    /// <summary>The most files of its own one finding holds.</summary>
    public const int MaxFiles = 20;

    /// <summary>What the report still lacks before it can be verified, in the plan's order; empty when complete.</summary>
    /// <param name="hasFile">A file of its own, or one on the result it cites.</param>
    public static IReadOnlyList<FindingMissing> Missing(ReleaseFinding finding, bool hasFile)
    {
        var missing = new List<FindingMissing>();
        Lacks(missing, FindingMissing.STEPS, finding.Steps);
        Lacks(missing, FindingMissing.ACTUAL, finding.Actual);
        Lacks(missing, FindingMissing.ENVIRONMENT, finding.Environment);
        Lacks(missing, FindingMissing.BUILD, finding.Build);
        Lacks(missing, FindingMissing.ACCOUNT, finding.Account);
        if (!hasFile && string.IsNullOrWhiteSpace(finding.NoFileReason))
        {
            missing.Add(FindingMissing.EVIDENCE);
        }

        if (finding.Kind == nameof(FindingKind.BUG))
        {
            Lacks(missing, FindingMissing.EXPECTED, finding.Expected);
            Lacks(missing, FindingMissing.DECIDED_BY, finding.DecidedBy);
        }

        return missing;
    }

    /// <summary>"Still fails" is offered: the found-in issue is a bug counted for testing and the release is not closed.</summary>
    public static bool IsReturnable(ReleaseStatus release, bool countedForTesting, bool isDefect) =>
        release != ReleaseStatus.CLOSED && countedForTesting && isDefect;

    /// <summary>Why a release takes no new finding, or null for a <c>CUT</c> one.</summary>
    public static FindingAnswer? RecordRefusal(ReleaseStatus release, string version) => release switch
    {
        ReleaseStatus.OPEN => new FindingAnswer.NotCut(),
        ReleaseStatus.CLOSED => new FindingAnswer.Frozen(
            $"Release {version} is closed, so no new finding is recorded in it."),
        _ => null,
    };

    /// <summary>A token records and edits findings only on a run its own person started; a person on any.</summary>
    public static bool MayWriteOnRun(ApiTokenPrincipal? token, Guid userId, Guid runStartedBy) =>
        token is null || userId == runStartedBy;

    /// <summary>
    /// Why this caller does not replace the report, or null: a token on another person's run, or a token changing the kind,
    /// which is a person's.
    /// </summary>
    public static FindingAnswer? WriterRefusal(
        string kind, FindingKind sent, ApiTokenPrincipal? token, Guid userId, Guid runStartedBy)
    {
        if (!MayWriteOnRun(token, userId, runStartedBy))
        {
            return new FindingAnswer.NotYourRun();
        }

        return token is not null && kind != sent.ToString() ? new FindingAnswer.PersonRequired() : null;
    }

    /// <summary>Why a finding takes no change, or null: its state, then the <c>rowVersion</c> the caller read.</summary>
    public static FindingAnswer? OpenRefusal(string status, int rowVersion, int read)
    {
        if (status != nameof(FindingStatus.OPEN))
        {
            return new FindingAnswer.NotOpen();
        }

        return rowVersion == read ? null : new FindingAnswer.Changed();
    }

    /// <summary>A question turned into a bug is a ruling, which says what was expected and what now decides it.</summary>
    public static bool IsRuling(string kind, FindingKind sent) =>
        kind == nameof(FindingKind.QUESTION) && sent == FindingKind.BUG;

    /// <summary>The members a ruling lacks, or null.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>>? RulingRefusal(FindingContent report)
    {
        var errors = new FieldErrors();
        if (report.Expected is null)
        {
            errors.Add("expected", "A ruling says what was expected.");
        }

        if (report.DecidedBy is null)
        {
            errors.Add("decidedBy", "A ruling says what now decides it.");
        }

        return errors.IsEmpty ? null : errors.ToDictionary();
    }

    /// <summary>The comment a ruled bug leaves on its found-in issue.</summary>
    public static string RulingComment(int number, string stackName, string version, FindingContent report) =>
        $"Finding {number} of {stackName} {version} ruled a bug.\n\n{report.Expected}\n\nSource: {report.DecidedBy}";

    /// <summary>Why a file of the finding stays, or null. A logged finding's evidence stays, and a closed release's.</summary>
    public static FindingAnswer? RemovalRefusal(string status, ReleaseStatus release, string version, bool mayRemove)
    {
        if (status == nameof(FindingStatus.LOGGED))
        {
            return new FindingAnswer.Logged();
        }

        if (release == ReleaseStatus.CLOSED)
        {
            return new FindingAnswer.Frozen($"Release {version} is closed, so its evidence stays.");
        }

        return mayRemove ? null : new FindingAnswer.NotYourFile();
    }

    /// <summary>
    /// The report as it will be stored; or the members at fault. <paramref name="asked"/> says which of <c>runId</c> (a
    /// create) and <c>rowVersion</c> (an update) has to be there.
    /// </summary>
    public static bool TryReadReport(
        [NotNullWhen(true)] FindingReportBody? body,
        FindingWrite asked,
        [NotNullWhen(true)] out FindingContent? content,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        var title = body?.Title?.Trim() ?? string.Empty;
        if (title.Length == 0)
        {
            errors.Add("title", "Say what goes wrong.");
        }
        else if (title.Length > MaxTitle)
        {
            errors.Add("title", $"Keep it to {MaxTitle} characters or fewer.");
        }

        if (body?.Kind is null)
        {
            errors.Add("kind", "Send BUG or QUESTION.");
        }

        if (asked == FindingWrite.Record && body?.RunId is null)
        {
            errors.Add("runId", "Name the run that found it.");
        }

        if (asked == FindingWrite.Replace && body?.RowVersion is not >= 1)
        {
            errors.Add("rowVersion", "Send the rowVersion you read.");
        }

        var drafts = body?.DraftIds?.Distinct().ToList() ?? [];
        if (drafts.Count > MaxFiles)
        {
            errors.Add("draftIds", TooManyFiles);
        }

        var steps = Optional(errors, "steps", body?.Steps, MaxSteps);
        var expected = Optional(errors, "expected", body?.Expected, MaxExpected);
        var decidedBy = Optional(errors, "decidedBy", body?.DecidedBy, MaxDecidedBy);
        var actual = Optional(errors, "actual", body?.Actual, MaxActual);
        var environment = Optional(errors, "environment", body?.Environment, MaxEnvironment);
        var build = Optional(errors, "build", body?.Build, MaxBuild);
        var account = Optional(errors, "account", body?.Account, MaxAccount);
        var noFileReason = Optional(errors, "noFileReason", body?.NoFileReason, MaxNoFileReason);
        if (!errors.IsEmpty || body is not { Kind: { } kind })
        {
            content = null;
            refused = errors.ToDictionary();
            return false;
        }

        content = new FindingContent(
            title, kind, body.Severity, steps, expected, decidedBy, actual, environment, build, account, noFileReason,
            Trimmed(body.FoundInKey), body.TestId, body.StillFails ?? false, body.StackId, Trimmed(body.SameAsKey), drafts);
        refused = null;
        return true;
    }

    /// <summary>A new finding's environment and build are its run's unless the report names its own.</summary>
    public static FindingContent FromRun(FindingContent report, string environment, string build) =>
        report with { Environment = report.Environment ?? environment, Build = report.Build ?? build };

    /// <summary>The note's text, trimmed; or the members at fault.</summary>
    public static bool TryReadNote(
        [NotNullWhen(true)] FindingNoteBody? body,
        [NotNullWhen(true)] out string? note,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        note = Optional(errors, "body", body?.Body, MaxNote);
        if (note is null)
        {
            errors.Add("body", "Write something first.");
        }

        if (!errors.IsEmpty || body is null || note is null)
        {
            refused = errors.ToDictionary();
            return false;
        }

        refused = null;
        return true;
    }

    public static string TooManyFiles => $"A finding holds at most {MaxFiles} files.";

    private static void Lacks(List<FindingMissing> missing, FindingMissing part, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            missing.Add(part);
        }
    }

    private static string? Trimmed(string? sent) => string.IsNullOrWhiteSpace(sent) ? null : sent.Trim();

    private static string? Optional(FieldErrors errors, string field, string? sent, int max)
    {
        var text = Trimmed(sent);
        if (text?.Length > max)
        {
            errors.Add(field, $"Keep it to {max} characters or fewer.");
        }

        return text;
    }
}
