namespace Tcms.Billing;

/// <summary>What a <c>billing</c> operation came to — the Java <c>GateResult</c> and <c>Outcome</c> as one set.</summary>
internal abstract record BillingOutcome<T>
{
    private BillingOutcome()
    {
    }

    /// <summary>The caller lacks the key: 403.</summary>
    public sealed record Forbidden : BillingOutcome<T>;

    /// <summary>No such card, project or expense, or one the caller cannot see, all alike: a bodiless 404.</summary>
    public sealed record Missing : BillingOutcome<T>;

    /// <summary>A field the caller can fix: 400.</summary>
    public sealed record Invalid(string Field, string Message) : BillingOutcome<T>;

    /// <summary>What is already stored refuses the request: 409.</summary>
    public sealed record Conflict(string Title, string Detail) : BillingOutcome<T>;

    /// <summary>Another writer took the row's <c>lock_version</c> first: 409, naming what to reload.</summary>
    public sealed record Stale(string Noun) : BillingOutcome<T>;

    public sealed record Written(T Value) : BillingOutcome<T>;

    public sealed record Removed : BillingOutcome<T>;
}
