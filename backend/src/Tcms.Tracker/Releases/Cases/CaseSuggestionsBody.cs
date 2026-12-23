namespace Tcms.Tracker.Releases.Cases;

/// <summary><c>CaseSuggestionsInput</c> as bound: every member nullable, so a missing one is a field error and not a default.</summary>
internal sealed record CaseSuggestionsBody(IReadOnlyList<CaseSuggestionBody?>? Suggestions);

/// <summary>One item of <see cref="CaseSuggestionsBody"/>.</summary>
internal sealed record CaseSuggestionBody(string? CaseKey, string? Reason);
