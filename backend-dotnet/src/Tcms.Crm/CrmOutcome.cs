namespace Tcms.Crm;

/// <summary>What a <c>crm</c> operation came to — the Java <c>GateResult</c> and <c>ClientService.Outcome</c> as one closed set.</summary>
internal abstract record CrmOutcome<T>
{
    private CrmOutcome()
    {
    }

    /// <summary>The caller lacks the key: 403.</summary>
    public sealed record Forbidden : CrmOutcome<T>;

    /// <summary>
    /// No such client, contact or project here — absent and another company's alike, so the answer is no oracle for ids in another
    /// tenancy: a bodiless 404.
    /// </summary>
    public sealed record Missing : CrmOutcome<T>;

    /// <summary>A field the caller can fix: 400.</summary>
    public sealed record Invalid(string Field, string Message) : CrmOutcome<T>;

    /// <summary>The target's present state refuses the request: 409.</summary>
    public sealed record Conflict(string Title, string Detail) : CrmOutcome<T>;

    /// <summary>Another writer took the row's <c>lock_version</c> first: 409, naming what to reload.</summary>
    public sealed record Stale(string Noun) : CrmOutcome<T>;

    public sealed record Written(T Value) : CrmOutcome<T>;

    public sealed record Removed : CrmOutcome<T>;
}
