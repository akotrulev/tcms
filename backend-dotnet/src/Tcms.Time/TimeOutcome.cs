namespace Tcms.Time;

/// <summary>What a <c>time</c> operation came to — the Java <c>GateResult</c> and the two sealed <c>Outcome</c>s as one set.</summary>
internal abstract record TimeOutcome<T>
{
    private TimeOutcome()
    {
    }

    /// <summary>The caller lacks the key: 403.</summary>
    public sealed record Forbidden : TimeOutcome<T>;

    /// <summary>No such period, entry or issue, or one the caller cannot see, all alike: a bodiless 404.</summary>
    public sealed record Missing : TimeOutcome<T>;

    /// <summary>A field the caller can fix: 400.</summary>
    public sealed record Invalid(string Field, string Message) : TimeOutcome<T>;

    /// <summary>The period's present state refuses the request: 409.</summary>
    public sealed record Conflict(string Title, string Detail) : TimeOutcome<T>;

    /// <summary>Another writer took the row's <c>lock_version</c> first: 409, naming what to reload.</summary>
    public sealed record Stale(string Noun) : TimeOutcome<T>;

    public sealed record Written(T Value) : TimeOutcome<T>;

    public sealed record Removed : TimeOutcome<T>;
}
