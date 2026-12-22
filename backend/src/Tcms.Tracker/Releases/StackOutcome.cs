using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>What a stack write came to; <see cref="StackEndpoints"/> maps each once.</summary>
internal abstract record StackOutcome
{
    private StackOutcome()
    {
    }

    public sealed record Created(Stack View) : StackOutcome;

    /// <summary>The <c>Idempotency-Key</c> had already made this stack.</summary>
    public sealed record Replayed(Stack View) : StackOutcome;

    public sealed record Written(Stack View) : StackOutcome;

    public sealed record Reordered(IReadOnlyList<Stack> Views) : StackOutcome;

    public sealed record Deleted : StackOutcome;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : StackOutcome;

    public sealed record NameTaken(string Name) : StackOutcome;

    public sealed record InUse(string Detail) : StackOutcome;

    public sealed record HasHistory(string Detail) : StackOutcome;

    public sealed record OrderIncomplete(string Detail) : StackOutcome;

    /// <summary>An API token sent the test procedure, which only a signed-in person sets.</summary>
    public sealed record PersonRequired : StackOutcome;

    /// <summary>Another writer moved the stack's <c>lock_version</c> first.</summary>
    public sealed record Stale : StackOutcome;
}
