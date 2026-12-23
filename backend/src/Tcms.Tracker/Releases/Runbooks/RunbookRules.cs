using System.Diagnostics.CodeAnalysis;

namespace Tcms.Tracker.Releases.Runbooks;

/// <summary>The input rules of a runbook (plan 045 §2). Pure; what a test names is checked against the project by the service.</summary>
internal static class RunbookRules
{
    public const int MaxNotes = 50_000;
    public const int MaxTitle = 200;
    public const int MaxTestBody = 10_000;
    public const int MaxCarries = 50;
    public const int MaxLiveTests = 300;

    /// <summary>A name this server computes is 16 characters; the column takes any length.</summary>
    public const int MaxCheckId = 64;

    /// <summary>A check line is a line of a sheet entry, so it is no longer than an entry.</summary>
    public const int MaxCheckText = Packs.PackRules.MaxBody;

    /// <summary>The notes as they will be stored, trimmed; a blank text clears them. Or the members at fault.</summary>
    public static bool TryReadNotes(
        RunbookNotesBody? body,
        [NotNullWhen(true)] out NotesContent? content,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        var text = body?.Body?.Trim();
        RequireText(errors, "body", text, MaxNotes, "Send the notes.");
        content = errors.IsEmpty ? new NotesContent(text!, body!.Replaces) : null;
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }

    /// <summary>The test as it will be stored, its texts trimmed; or the members at fault.</summary>
    /// <param name="replacing">A save of an existing test, which has to name the revision it replaces.</param>
    public static bool TryReadTest(
        RunbookTestBody? body,
        bool replacing,
        [NotNullWhen(true)] out TestContent? content,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        var title = body?.Title?.Trim() ?? string.Empty;
        if (title.Length is 0 or > MaxTitle)
        {
            errors.Add("title", $"Give the test a title of {MaxTitle} characters or fewer.");
        }

        var text = body?.Body?.Trim();
        RequireText(errors, "body", text, MaxTestBody, "Send what to arrange, do and expect.");
        var carries = ReadCarries(errors, body?.Carries);
        var caseKeys = ReadCaseKeys(errors, body?.CaseKeys);
        if (replacing && body?.Replaces is null)
        {
            errors.Add("replaces", "Send the revisionId of the test as you read it.");
        }

        content = errors.IsEmpty
            ? new TestContent(
                title, text!, carries, caseKeys, body!.StackId, body.EveryRun ?? false, body.Retired ?? false,
                replacing ? body.Replaces : null)
            : null;
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }

    private static void RequireText(FieldErrors errors, string field, string? trimmed, int limit, string missing)
    {
        if (trimmed is null)
        {
            errors.Add(field, missing);
        }
        else if (trimmed.Length > limit)
        {
            errors.Add(field, $"Keep it to {limit} characters or fewer.");
        }
    }

    /// <summary>A check's text without its id is refused: it would otherwise be read as carrying the whole issue.</summary>
    private static List<CarryContent> ReadCarries(FieldErrors errors, IReadOnlyList<CarriedCheckBody?>? sent)
    {
        if (sent is null)
        {
            return [];
        }

        if (sent.Count > MaxCarries)
        {
            errors.Add("carries", $"Keep to {MaxCarries} carried checks or fewer.");
            return [];
        }

        var carries = new List<CarryContent>(sent.Count);
        for (var index = 0; index < sent.Count; index++)
        {
            var key = Given(sent[index]?.IssueKey);
            var checkId = Given(sent[index]?.CheckId);
            var checkText = Given(sent[index]?.CheckText);
            if (key is null)
            {
                errors.Add($"carries[{index}].issueKey", "Name the issue this carries out.");
            }

            if (checkId is null && checkText is not null)
            {
                errors.Add($"carries[{index}].checkId", "Send the checkId with its text, or leave both out to carry the whole issue.");
            }

            if (checkId?.Length > MaxCheckId)
            {
                errors.Add($"carries[{index}].checkId", "Send back the checkId you read, unchanged.");
            }

            if (checkText?.Length > MaxCheckText)
            {
                errors.Add($"carries[{index}].checkText", $"Keep it to {MaxCheckText} characters or fewer.");
            }

            carries.Add(new CarryContent(key ?? string.Empty, checkId, checkText));
        }

        return carries;
    }

    private static List<string> ReadCaseKeys(FieldErrors errors, IReadOnlyList<string?>? sent)
    {
        if (sent is null)
        {
            return [];
        }

        if (sent.Any(key => Given(key) is null))
        {
            errors.Add("caseKeys", "Name each test case by its key.");
        }

        return sent.Select(Given).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
    }

    private static string? Given(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
