using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>What reading or writing a finding came to (plan 046).</summary>
internal abstract record FindingAnswer
{
    private FindingAnswer()
    {
    }

    /// <summary>The span's outcome attribute.</summary>
    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record Listed(FindingSummaryPage Page) : FindingAnswer;

    public sealed record Read(Finding View) : FindingAnswer;

    public sealed record Recorded(Finding View) : FindingAnswer;

    /// <summary>The <c>Idempotency-Key</c> had already recorded this one.</summary>
    public sealed record Replayed(Finding View) : FindingAnswer;

    public sealed record Noted(FindingNote Note) : FindingAnswer;

    public sealed record FileRemoved : FindingAnswer;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : FindingAnswer;

    /// <summary>The release is still open.</summary>
    public sealed record NotCut : FindingAnswer;

    public sealed record Frozen(string Detail) : FindingAnswer;

    /// <summary>The in-app or the server assistant, or a CI credential.</summary>
    public sealed record AssistantNotAllowed : FindingAnswer;

    public sealed record PersonRequired : FindingAnswer;

    /// <summary>A token asked to write on a run somebody else started.</summary>
    public sealed record NotYourRun : FindingAnswer;

    /// <summary>The file is somebody else's and the caller does not manage the project.</summary>
    public sealed record NotYourFile : FindingAnswer;

    public sealed record NotAReleaseIssue : FindingAnswer;

    public sealed record NotARunResult : FindingAnswer;

    public sealed record NotYourDraft : FindingAnswer;

    /// <summary><c>rowVersion</c> is not current.</summary>
    public sealed record Changed : FindingAnswer;

    public sealed record NotOpen : FindingAnswer;

    /// <summary>A logged finding keeps its files.</summary>
    public sealed record Logged : FindingAnswer;

    public sealed record Similar(SimilarToFinding Found) : FindingAnswer;

    /// <summary>A question is ruled a bug before it is logged.</summary>
    public sealed record Question : FindingAnswer;

    public sealed record Incomplete(string Detail) : FindingAnswer;

    public sealed record NotReturnable : FindingAnswer;

    /// <summary>The issue named as already describing it is an epic or done.</summary>
    public sealed record IssueNotOpen : FindingAnswer;

    public sealed record NotADuplicateTarget : FindingAnswer;

    /// <summary>Somebody recorded or cleared the issue's verdict since the caller read it.</summary>
    public sealed record CheckChanged : FindingAnswer;

    /// <summary>Another write moved the found-in issue while the verdict was recorded.</summary>
    public sealed record IssueStale : FindingAnswer;

    /// <summary>Logging writes an issue, which this caller may not.</summary>
    public sealed record MayNotWriteIssues : FindingAnswer;

    public sealed record NotFound : FindingAnswer;
}
