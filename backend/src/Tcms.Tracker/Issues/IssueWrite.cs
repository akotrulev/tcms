using IssueView = Tcms.Http.Contract.Issue;

namespace Tcms.Tracker.Issues;

/// <summary>What a create, edit or delete did — the Java <c>IssueService.Outcome</c> behind its <c>GateResult</c>.</summary>
public abstract record IssueWrite
{
    private IssueWrite()
    {
    }

    /// <summary>The span's outcome.</summary>
    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record NotFound : IssueWrite;

    public sealed record Forbidden : IssueWrite;

    /// <summary>An API token asked for what only a signed-in person does (plan 043).</summary>
    public sealed record PersonRequired : IssueWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : IssueWrite;

    public sealed record Created(IssueView View) : IssueWrite;

    /// <summary>The <c>Idempotency-Key</c> had already created this issue.</summary>
    public sealed record Replayed(IssueView View) : IssueWrite;

    public sealed record Updated(IssueView View) : IssueWrite;

    public sealed record Deleted : IssueWrite;

    public sealed record HasChildren(int Count) : IssueWrite;

    /// <summary>A plan 036 rule refused the stack or release change: <paramref name="Type"/> is the <c>422</c>'s stable code.</summary>
    public sealed record Refused(string Type, string Detail) : IssueWrite;

    /// <summary>The status move that include or exclude needs was refused by the workflow or the close guard.</summary>
    public sealed record NotMoved(TransitionOutcome Refusal) : IssueWrite;

    /// <summary>Another write landed between the read and the save.</summary>
    public sealed record Stale : IssueWrite;
}
