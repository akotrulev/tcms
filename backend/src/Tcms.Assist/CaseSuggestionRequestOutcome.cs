namespace Tcms.Assist;

/// <summary>What became of a request for case suggestions.</summary>
internal abstract record CaseSuggestionRequestOutcome
{
    private CaseSuggestionRequestOutcome()
    {
    }

    /// <summary>The job now queued, or the one already open for the issue.</summary>
    public sealed record Queued(Guid JobId) : CaseSuggestionRequestOutcome;

    /// <summary>The caller cannot see the issue's project.</summary>
    public sealed record Unreachable : CaseSuggestionRequestOutcome;

    /// <summary>An API token asked: the job runs on a person's account.</summary>
    public sealed record PersonRequired : CaseSuggestionRequestOutcome;

    /// <summary>The caller lacks <c>project:contribute</c>.</summary>
    public sealed record Denied : CaseSuggestionRequestOutcome;

    public sealed record AssistDisabled : CaseSuggestionRequestOutcome;
}
