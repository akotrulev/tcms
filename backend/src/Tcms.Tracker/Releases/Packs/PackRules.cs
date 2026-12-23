using System.Diagnostics.CodeAnalysis;
using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Runbooks;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>The rules of a part's sheet (plan 044 §2): the writer table, the input limits and the flags a read shows. Pure.</summary>
internal static class PackRules
{
    public const int MaxBody = 20_000;
    public const int MaxQuestions = 10;
    public const int MaxQuestionText = 500;
    public const int MaxNote = 2_000;

    /// <summary>A version this server computes is 64 characters; the column itself takes any length.</summary>
    public const int MaxMaterialVersion = 200;

    public const int MaxMaterialDescription = 8_000;
    public const int MaxMaterialComments = 30;
    public const int MaxMaterialCommentText = 2_000;
    public const int MaxMaterialSpecs = 10;
    public const int MaxMaterialExcerpt = 2_000;
    public const int MaxMaterialVerdicts = 5;

    /// <summary>A sheet exists from the cut on; a closed release is still read.</summary>
    public static PackOutcome? ReadRefusal(ReleaseStatus status) =>
        status == ReleaseStatus.OPEN ? new PackOutcome.NotCut() : null;

    /// <summary>Entries and the note are written while the release is cut, in production or not.</summary>
    public static PackOutcome? WriteRefusal(ReleaseStatus status, string version) => status switch
    {
        ReleaseStatus.OPEN => new PackOutcome.NotCut(),
        ReleaseStatus.CLOSED => new PackOutcome.Frozen($"Release {version} is closed, so its sheets no longer change."),
        _ => null,
    };

    /// <summary>
    /// Who may write an entry. A person saves any entry but must name the version they replace; a token is refused on a held
    /// one unless a redraft was asked for, and may leave the version out. A version sent for no entry is not current.
    /// </summary>
    /// <param name="byPerson">A signed-in session, not an API token.</param>
    /// <param name="current">The <c>lockVersion</c> of the stored entry, or null when there is none.</param>
    /// <param name="sent">The <c>lockVersion</c> the request names.</param>
    public static EntryDecision Decide(bool byPerson, bool held, bool redraftRequested, long? current, long? sent)
    {
        var saved = byPerson ? EntryDecision.SaveHeld : EntryDecision.SaveDrafted;
        if (!byPerson && held && !redraftRequested)
        {
            return EntryDecision.Held;
        }

        var stale = sent is null ? byPerson && current is not null : sent != current;
        return stale ? EntryDecision.Changed : saved;
    }

    /// <summary>The entry as it will be stored, its texts trimmed; or the members at fault.</summary>
    public static bool TryReadEntry(
        PackEntryBody? body,
        [NotNullWhen(true)] out EntryContent? content,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        var text = body?.Body?.Trim() ?? string.Empty;
        Require(errors, "body", text, MaxBody, "Write what to check.");
        var questions = ReadQuestions(errors, body?.Questions);
        if (body?.EvidenceOnly is null)
        {
            errors.Add("evidenceOnly", "Say whether this is closed by evidence only.");
        }

        var version = string.IsNullOrWhiteSpace(body?.MaterialVersion) ? null : body.MaterialVersion.Trim();
        if (version?.Length > MaxMaterialVersion)
        {
            errors.Add("materialVersion", "Send back the materialVersion you read, unchanged.");
        }

        content = errors.IsEmpty
            ? new EntryContent(
                text, questions, body!.EvidenceOnly.GetValueOrDefault(), body.NoScreen, version, body.LockVersion)
            : null;
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }

    /// <summary>The note as it should now be, a blank one clearing it; or the members at fault.</summary>
    public static bool TryReadNote(
        PackNoteBody? body,
        [NotNullWhen(true)] out NoteContent? content,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        if (body?.Part is not >= 1)
        {
            errors.Add("part", "Send a part number of 1 or more.");
        }

        var note = string.IsNullOrWhiteSpace(body?.Note) ? null : body.Note.Trim();
        if (note?.Length > MaxNote)
        {
            errors.Add("note", $"Keep the note to {MaxNote} characters or fewer.");
        }

        content = errors.IsEmpty ? new NoteContent(body!.AreaId, body.Part.GetValueOrDefault(), note) : null;
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }

    /// <summary>Whether a writer should write the issue: it has no entry, or a redraft was asked for. A changed issue is not enough.</summary>
    public static bool ShouldWrite(bool hasEntry, bool redraftRequested) => !hasEntry || redraftRequested;

    /// <summary>The verdict that failed, while the issue reads as failed or ready to re-test.</summary>
    public static TestVerdictSummary? FailedOf(IssueTestState state, TestVerdictSummary? current) =>
        state is IssueTestState.FAILED or IssueTestState.RETEST ? current : null;

    /// <summary>The issue is ready to re-test and the entry was written before it entered that status.</summary>
    public static bool BeforeFix(IssueTestState state, DateTime writtenAt, DateTime statusEnteredAt) =>
        state == IssueTestState.RETEST && writtenAt < statusEnteredAt;

    /// <summary>Must-test by the issue's own mark or a listed task's.</summary>
    public static bool MustTest(ReleaseIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return issue.MustTest || issue.Tasks.Any(task => task.MustTest);
    }

    /// <summary>
    /// Each check line of an entry, in the entry's order, with the tests that carry it for the issue or a task under it and each
    /// one's newest result of the release. A line no test carries has none.
    /// </summary>
    /// <param name="issueKeys">The issue's key and its listed tasks'.</param>
    /// <param name="tests">The tests a run of the part takes, by number.</param>
    /// <param name="latest">The newest result of each test some run of the release reported, by test.</param>
    public static IReadOnlyList<PackCheck> ChecksOf(
        IReadOnlyList<CheckLine> lines,
        IReadOnlySet<string> issueKeys,
        IReadOnlyList<LiveRunbookTest> tests,
        IReadOnlyDictionary<Guid, LatestTestResult> latest) =>
        lines
            .Select(line => new PackCheck(
                line.CheckId,
                tests
                    .Where(test => test.Carries.Any(
                        carry => carry.CheckId == line.CheckId && issueKeys.Contains(carry.IssueKey)))
                    .Select(test => CheckTestOf(test, latest.GetValueOrDefault(test.Id)))
                    .ToList(),
                line.Text))
            .ToList();

    private static PackCheckTest CheckTestOf(LiveRunbookTest test, LatestTestResult? run) =>
        new(test.Key, run?.Outcome, run?.RunId, run?.RunNumber, test.Id, test.Title);

    /// <summary>Close by evidence: every issue of the part has an entry and every entry is evidence only.</summary>
    public static bool ClosedByEvidence(IReadOnlyCollection<PackIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        return issues.Count > 0 && issues.All(issue => issue.Entry?.EvidenceOnly == true);
    }

    /// <summary>
    /// Whether a link is something a writer can be told of: a page of the product, or an address outside it. A file or a
    /// commit named with no address is neither.
    /// </summary>
    public static bool IsNamedInMaterial(IssueDocLinkTargetKind kind, string? externalUrl) =>
        kind == IssueDocLinkTargetKind.DOC_BLOCK || externalUrl is not null;

    /// <summary>At most <paramref name="limit"/> characters, never ending in half of a surrogate pair.</summary>
    [return: NotNullIfNotNull(nameof(text))]
    public static string? Cut(string? text, int limit) =>
        text is null || text.Length <= limit ? text : text[..(char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit)];

    private static IReadOnlyList<PackQuestion> ReadQuestions(FieldErrors errors, IReadOnlyList<PackQuestionBody?>? sent)
    {
        if (sent is null)
        {
            errors.Add("questions", "Send the open questions, or an empty list.");
            return [];
        }

        if (sent.Count > MaxQuestions)
        {
            errors.Add("questions", $"Keep to {MaxQuestions} open questions or fewer.");
            return [];
        }

        return sent
            .Select((open, index) =>
            {
                var question = open?.Question?.Trim() ?? string.Empty;
                var assume = open?.Assume?.Trim() ?? string.Empty;
                Require(errors, $"questions[{index}].question", question, MaxQuestionText, "Write the question.");
                Require(errors, $"questions[{index}].assume", assume, MaxQuestionText, "Write what to assume until it is answered.");
                return new PackQuestion(assume, question);
            })
            .ToList();
    }

    private static void Require(FieldErrors errors, string field, string trimmed, int limit, string blank)
    {
        if (trimmed.Length == 0)
        {
            errors.Add(field, blank);
        }
        else if (trimmed.Length > limit)
        {
            errors.Add(field, $"Keep it to {limit} characters or fewer.");
        }
    }
}
