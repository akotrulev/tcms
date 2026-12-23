using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Cases;

/// <summary>What an operation on an issue's case suggestions came to, for a caller the gate let in.</summary>
internal abstract record CaseSuggestionOutcome
{
    private CaseSuggestionOutcome()
    {
    }

    internal sealed record Listed(IReadOnlyList<CaseSuggestion> Waiting) : CaseSuggestionOutcome;

    internal sealed record Suggested(CaseSuggestionsOutcome Result) : CaseSuggestionOutcome;

    /// <summary>A decision stands; the issue's linked cases after it.</summary>
    internal sealed record Decided(IReadOnlyList<IssueTestCase> Linked) : CaseSuggestionOutcome;

    internal sealed record Material(CaseSuggestionMaterial Issue) : CaseSuggestionOutcome;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : CaseSuggestionOutcome;

    internal sealed record PersonRequired : CaseSuggestionOutcome;

    /// <summary>The suggestion was decided the other way.</summary>
    internal sealed record AlreadyDecided : CaseSuggestionOutcome;

    internal sealed record NotFound : CaseSuggestionOutcome;

    /// <summary>Another writer linked the same case to the issue first.</summary>
    internal sealed record Stale : CaseSuggestionOutcome;
}
