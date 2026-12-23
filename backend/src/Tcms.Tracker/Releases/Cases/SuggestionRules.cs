using System.Diagnostics.CodeAnalysis;
using Tcms.Http.Contract;
using SuggestionRow = Tcms.Tracker.Persistence.IssueCaseSuggestion;

namespace Tcms.Tracker.Releases.Cases;

/// <summary>A live case of the issue's project, as far as suggesting it for that issue goes.</summary>
/// <param name="SuggestionStatus">The status of the issue's suggestion of the case, or null when there never was one.</param>
internal sealed record CaseStanding(Guid CaseId, bool Deprecated, bool Linked, string? SuggestionStatus);

/// <summary>One case a caller suggests: its key and why, the reason trimmed.</summary>
internal sealed record SuggestionLine(string CaseKey, string Reason);

/// <summary>What became of one line: the case to add, or why nothing was added.</summary>
internal sealed record Judgement(SuggestionLine Line, Guid? CaseId, ItemsSkipped? Skipped);

/// <summary>What deciding a suggestion comes to.</summary>
internal enum SuggestionDecision
{
    Apply,
    Repeat,
    Refuse,
}

/// <summary>The rules of suggesting a case for an issue and deciding it (plan 047 §2). Pure.</summary>
internal static class SuggestionRules
{
    public const int MaxPerRequest = 20;
    public const int MaxReason = 500;
    public const int MaxWaiting = 20;
    public const int MaxCandidates = 200;

    /// <summary>The suggestions as they will be judged, their reasons trimmed; or the members at fault.</summary>
    public static bool TryRead(
        CaseSuggestionsBody? body,
        [NotNullWhen(true)] out IReadOnlyList<SuggestionLine>? lines,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        var sent = body?.Suggestions ?? [];
        var read = new List<SuggestionLine>();
        if (sent.Count is 0 or > MaxPerRequest)
        {
            errors.Add("suggestions", $"Send 1 to {MaxPerRequest} suggestions.");
        }
        else
        {
            read.AddRange(sent.Select((item, index) => ReadLine(errors, item, index)));
        }

        lines = errors.IsEmpty ? read : null;
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }

    /// <summary>Why the case is not suggested, the first that applies; null when it is.</summary>
    /// <param name="found">The live case of the key in the issue's project, or null when there is none.</param>
    /// <param name="waiting">How many suggestions already wait for the issue.</param>
    public static ItemsSkipped? Refusal(CaseStanding? found, int waiting) => found switch
    {
        null => ItemsSkipped.NOT_FOUND,
        { Deprecated: true } => ItemsSkipped.DEPRECATED,
        { Linked: true } => ItemsSkipped.ALREADY_LINKED,
        { SuggestionStatus: SuggestionRow.Pending } => ItemsSkipped.ALREADY_SUGGESTED,
        { SuggestionStatus: not null } => ItemsSkipped.ALREADY_DECIDED,
        _ => waiting >= MaxWaiting ? ItemsSkipped.TOO_MANY : null,
    };

    /// <summary>Each line judged in the order sent, one that is added counting against the lines after it.</summary>
    /// <param name="cases">The live cases of the issue's project that the lines name, by key.</param>
    public static IReadOnlyList<Judgement> Judge(
        IReadOnlyList<SuggestionLine> lines, IReadOnlyDictionary<string, CaseStanding> cases, int waiting)
    {
        var added = new HashSet<Guid>();
        var judgements = new List<Judgement>(lines.Count);
        foreach (var line in lines)
        {
            var found = cases.GetValueOrDefault(line.CaseKey);
            if (found is not null && added.Contains(found.CaseId))
            {
                found = found with { SuggestionStatus = SuggestionRow.Pending };
            }

            var skipped = Refusal(found, waiting + added.Count);
            if (skipped is null)
            {
                added.Add(found!.CaseId);
            }

            judgements.Add(new Judgement(line, skipped is null ? found!.CaseId : null, skipped));
        }

        return judgements;
    }

    /// <summary>A waiting suggestion is decided once; deciding it the same way again changes nothing.</summary>
    public static SuggestionDecision Decide(string status, bool accept)
    {
        if (status == SuggestionRow.Pending)
        {
            return SuggestionDecision.Apply;
        }

        return status == (accept ? SuggestionRow.Accepted : SuggestionRow.Rejected)
            ? SuggestionDecision.Repeat
            : SuggestionDecision.Refuse;
    }

    private static SuggestionLine ReadLine(FieldErrors errors, CaseSuggestionBody? item, int index)
    {
        var key = item?.CaseKey ?? string.Empty;
        var reason = item?.Reason?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(key) || key.Contains('\0', StringComparison.Ordinal))
        {
            errors.Add($"suggestions[{index}].caseKey", "Name the case by its key.");
        }

        if (reason.Length is 0 or > MaxReason || reason.Contains('\0', StringComparison.Ordinal))
        {
            errors.Add($"suggestions[{index}].reason", $"Say which behaviour the case checks, in 1 to {MaxReason} characters.");
        }

        return new SuggestionLine(key, reason);
    }
}
