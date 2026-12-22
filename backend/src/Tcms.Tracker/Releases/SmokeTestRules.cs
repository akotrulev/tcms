using System.Diagnostics.CodeAnalysis;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>The shape of <c>SmokeTestInput</c> (plan 043). Pure.</summary>
internal static class SmokeTestRules
{
    /// <summary>The smoke test as it will be stored, its note trimmed and a blank one absent; or the members at fault.</summary>
    public static bool TryRead(
        SmokeTestBody? body,
        [NotNullWhen(true)] out RecordedSmokeTest? smoke,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        var result = body?.Result is { } sent ? Enum.Parse<SmokeTestResult>(sent.ToString()) : (SmokeTestResult?)null;
        var note = string.IsNullOrWhiteSpace(body?.Note) ? null : body.Note.Trim();
        if (result is null)
        {
            errors.Add("result", "Send PASS or FAIL.");
        }

        if (result is SmokeTestResult.FAIL && note is null)
        {
            errors.Add("note", "Say what failed.");
        }
        else if (note?.Length > TestVerdictRules.MaxNote)
        {
            errors.Add("note", $"Keep the note to {TestVerdictRules.MaxNote} characters or fewer.");
        }

        smoke = errors.IsEmpty ? new RecordedSmokeTest(result.GetValueOrDefault(), note) : null;
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }
}
