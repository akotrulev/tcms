using System.Diagnostics.CodeAnalysis;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tracker.Persistence;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>
/// When a finding is complete, who writes it and when, what it may be logged or closed as, and the shape of what they send
/// (plan 046). Pure.
/// </summary>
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
    public const int MaxCloseNote = 2000;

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

    /// <summary>
    /// Why a finding is not verified, or null: its state and version, then that it is a question, then what it lacks.
    /// </summary>
    public static FindingAnswer? LogRefusal(
        string status, int rowVersion, int read, string kind, IReadOnlyList<FindingMissing> missing)
    {
        if (OpenRefusal(status, rowVersion, read) is { } closed)
        {
            return closed;
        }

        if (kind == nameof(FindingKind.QUESTION))
        {
            return new FindingAnswer.Question();
        }

        return missing.Count == 0 ? null : new FindingAnswer.Incomplete(IncompleteDetail(missing));
    }

    /// <summary>Why "still fails" is refused, or null: a closed release takes no verdict, then <see cref="IsReturnable"/>.</summary>
    public static FindingAnswer? ReturnRefusal(ReleaseStatus release, string version, bool returnable)
    {
        if (release == ReleaseStatus.CLOSED)
        {
            return new FindingAnswer.Frozen(
                $"Release {version} is closed, so no verdict is recorded in it. Log the finding as a new bug or as already known.");
        }

        return returnable ? null : new FindingAnswer.NotReturnable();
    }

    /// <summary>Why a finding is not added to an issue, or null: the issue is open and no epic.</summary>
    public static FindingAnswer? ExistingRefusal(IssueLevel level, IssueStatusKind status) =>
        level == IssueLevel.EPIC || status == IssueStatusKind.DONE ? new FindingAnswer.IssueNotOpen() : null;

    /// <summary>
    /// Why a finding is not opened again, or null. A closed one is, and a logged one whose log made no issue of its own to
    /// stand on: it was added to an issue, or its issue was deleted. Then the <c>rowVersion</c> the caller read.
    /// </summary>
    public static FindingAnswer? ReopenRefusal(string status, string? outcome, bool issueLive, int rowVersion, int read)
    {
        var reopens = status == nameof(FindingStatus.CLOSED)
            || (status == nameof(FindingStatus.LOGGED) && (outcome == nameof(FindingOutcome.EXISTING) || !issueLive));
        if (!reopens)
        {
            return new FindingAnswer.NotOpen();
        }

        return rowVersion == read ? null : new FindingAnswer.Changed();
    }

    /// <summary>A duplicate names another finding of the project that is not itself closed as one.</summary>
    /// <param name="target">The finding named, as it stands, or null when the project has none of that id.</param>
    public static bool IsDuplicateTarget(Guid findingId, ReleaseFinding? target) =>
        target is not null && target.Id != findingId && target.CloseReason != nameof(FindingCloseReason.DUPLICATE);

    /// <summary>Closing a question as not a bug is a ruling, which its found-in issue is told of.</summary>
    public static bool IsNotABugRuling(string kind, FindingCloseReason reason) =>
        kind == nameof(FindingKind.QUESTION) && reason == FindingCloseReason.NOT_A_BUG;

    /// <summary>The comment a question ruled not a bug leaves on its found-in issue.</summary>
    public static string NotABugComment(int number, string stackName, string version, string? note) =>
        $"Finding {number} of {stackName} {version} ruled not a bug.\n\n{note}";

    /// <summary>The comment on an issue a finding is added to: that it was seen again, then the report.</summary>
    public static string SeenAgainComment(int number, string stackName, string version, string report) =>
        $"Seen again by testing in {stackName} {version} (finding {number}).\n\n{report}";

    /// <summary>The note of the failed verdict a returned finding records.</summary>
    public static string ReturnNote(int number, string title, string? actual) => $"Finding {number}: {title}\n\n{actual}";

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

    /// <summary>
    /// The log as asked; or the members at fault. <c>checked</c> belongs to <c>RETURNED</c> and <c>issueKey</c> to
    /// <c>EXISTING</c>: each is required there and refused elsewhere.
    /// </summary>
    public static bool TryReadLog(
        [NotNullWhen(true)] FindingLogBody? body,
        [NotNullWhen(true)] out FindingLogging? logging,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        if (body?.RowVersion is not >= 1)
        {
            errors.Add("rowVersion", "Send the rowVersion you read.");
        }

        if (body?.Outcome is null)
        {
            errors.Add("outcome", "Send NEW_BUG, RETURNED or EXISTING.");
        }

        var title = Optional(errors, "title", body?.Title, MaxTitle);
        var issueKey = Trimmed(body?.IssueKey);
        if (body?.Outcome is { } outcome)
        {
            Belongs(errors, "checked", body.Checked is not null, outcome == FindingOutcome.RETURNED,
                "Say what you checked: the screen or the API only.", "Only a finding that still fails names what was checked.");
            Belongs(errors, "issueKey", issueKey is not null, outcome == FindingOutcome.EXISTING,
                "Name the issue that already describes it.", "Only an already known finding names an issue.");
        }

        if (!errors.IsEmpty || body is not { RowVersion: { } rowVersion, Outcome: { } chosen })
        {
            logging = null;
            refused = errors.ToDictionary();
            return false;
        }

        var surface = body.Checked is { } sent ? Enum.Parse<CheckedSurface>(sent.ToString()) : (CheckedSurface?)null;
        logging = new FindingLogging(
            rowVersion, chosen, title, body.Priority, body.StackId, body.AreaId, surface, body.Replaces, issueKey);
        refused = null;
        return true;
    }

    /// <summary>
    /// The close as asked; or the members at fault. Not a bug and cannot reproduce say why; <c>duplicateOfId</c> is sent
    /// exactly for a duplicate.
    /// </summary>
    public static bool TryReadClosure(
        [NotNullWhen(true)] FindingClosureBody? body,
        [NotNullWhen(true)] out FindingClosing? closing,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        if (body?.RowVersion is not >= 1)
        {
            errors.Add("rowVersion", "Send the rowVersion you read.");
        }

        if (body?.Reason is null)
        {
            errors.Add("reason", "Send NOT_A_BUG, CANNOT_REPRODUCE or DUPLICATE.");
        }

        var note = Optional(errors, "note", body?.Note, MaxCloseNote);
        if (body?.Reason is { } reason)
        {
            if (note is null && reason != FindingCloseReason.DUPLICATE)
            {
                errors.Add("note", "Say why.");
            }

            Belongs(errors, "duplicateOfId", body.DuplicateOfId is not null, reason == FindingCloseReason.DUPLICATE,
                "Name the finding it duplicates.", "Only a duplicate names another finding.");
        }

        if (!errors.IsEmpty || body is not { RowVersion: { } rowVersion, Reason: { } chosen })
        {
            closing = null;
            refused = errors.ToDictionary();
            return false;
        }

        closing = new FindingClosing(rowVersion, chosen, note, body.DuplicateOfId);
        refused = null;
        return true;
    }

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

    private static string IncompleteDetail(IReadOnlyList<FindingMissing> missing) =>
        $"The report is not complete. Still missing: {string.Join(", ", missing.Select(Named))}.";

    private static string Named(FindingMissing part) => part switch
    {
        FindingMissing.STEPS => "the steps",
        FindingMissing.ACTUAL => "what happened",
        FindingMissing.ENVIRONMENT => "the environment",
        FindingMissing.BUILD => "the build",
        FindingMissing.ACCOUNT => "the account",
        FindingMissing.EVIDENCE => "a file, or why there is none",
        FindingMissing.EXPECTED => "the expected result",
        FindingMissing.DECIDED_BY => "what decided the expected result",
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null),
    };

    /// <summary>A member that is required exactly when <paramref name="wanted"/> and refused otherwise.</summary>
    private static void Belongs(
        FieldErrors errors, string field, bool sent, bool wanted, string lacking, string stray)
    {
        if (sent != wanted)
        {
            errors.Add(field, wanted ? lacking : stray);
        }
    }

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
