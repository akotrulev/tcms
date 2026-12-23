using System.Diagnostics.CodeAnalysis;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>The shape of <c>TestVerdictInput</c> (plan 043). Pure.</summary>
internal static class TestVerdictRules
{
    /// <summary>The longest note, the column's and the contract's limit.</summary>
    public const int MaxNote = 20000;

    /// <summary>The verdict as it will be stored, its note trimmed and a blank one absent; or the members at fault.</summary>
    public static bool TryRead(
        TestVerdictBody? body,
        [NotNullWhen(true)] out RecordedVerdict? verdict,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        var result = body?.Result is { } sent ? Enum.Parse<TestVerdictResult>(sent.ToString()) : (TestVerdictResult?)null;
        var note = string.IsNullOrWhiteSpace(body?.Note) ? null : body.Note.Trim();
        if (result is null)
        {
            errors.Add("result", "Send PASS, FAIL or NOT_TESTED.");
        }

        if (result is TestVerdictResult.PASS or TestVerdictResult.FAIL && body?.Checked is null)
        {
            errors.Add("checked", "Say what you checked: the screen, the API only, or evidence only.");
        }
        else if (result is TestVerdictResult.NOT_TESTED && body?.Checked is not null)
        {
            errors.Add("checked", "Nothing was checked on an issue that was not tested.");
        }

        if (result is TestVerdictResult.FAIL or TestVerdictResult.NOT_TESTED && note is null)
        {
            errors.Add("note", "Say why.");
        }
        else if (note?.Length > MaxNote)
        {
            errors.Add("note", $"Keep the note to {MaxNote} characters or fewer.");
        }

        verdict = errors.IsEmpty ? new RecordedVerdict(result.GetValueOrDefault(), body?.Checked, note) : null;
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }
}

/// <summary>A verdict ready to be added: what was decided, what was looked at, and why.</summary>
internal sealed record RecordedVerdict(TestVerdictResult Result, CheckedSurface? Checked, string? Note);
