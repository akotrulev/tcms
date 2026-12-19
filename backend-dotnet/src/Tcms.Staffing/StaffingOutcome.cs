namespace Tcms.Staffing;

/// <summary>What a <c>staffing</c> operation came to — the Java <c>GateResult</c> and the two sealed <c>Outcome</c>s as one set.</summary>
internal abstract record StaffingOutcome<T>
{
    private StaffingOutcome()
    {
    }

    /// <summary>The caller lacks the key: 403.</summary>
    public sealed record Forbidden : StaffingOutcome<T>;

    /// <summary>No such person, project, absence or allocation, or one the caller cannot see, all alike: a bodiless 404.</summary>
    public sealed record Missing : StaffingOutcome<T>;

    /// <summary>A field the caller can fix: 400.</summary>
    public sealed record Invalid(string Field, string Message) : StaffingOutcome<T>;

    /// <summary>What is already stored refuses the request: 409.</summary>
    public sealed record Conflict(string Title, string Detail) : StaffingOutcome<T>;

    /// <summary>Another writer took the row's <c>lock_version</c> first: 409, naming what to reload.</summary>
    public sealed record Stale(string Noun) : StaffingOutcome<T>;

    public sealed record Written(T Value) : StaffingOutcome<T>;

    public sealed record Removed : StaffingOutcome<T>;
}
