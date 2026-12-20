using Tcms.Http.Contract;

namespace Tcms.Repository.Conditions;

/// <summary>What a library write did — the Java <c>ConditionService.Outcome</c>, sealed so the endpoint's one mapping is exhaustive.</summary>
public abstract record ConditionWrite
{
    private ConditionWrite()
    {
    }

    /// <summary>Unreachable project, or — on the edit — an id that is not a live entry of it: one bodiless 404, so this is no existence oracle.</summary>
    public sealed record NotFound : ConditionWrite;

    /// <summary>Readable, and <c>project:contribute</c> is not held.</summary>
    public sealed record Forbidden : ConditionWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ConditionWrite;

    /// <summary>A stale <c>If-Match</c>, or a write that raced this one: somebody else edited the entry since the client read it.</summary>
    public sealed record Stale : ConditionWrite;

    public sealed record Created(Condition View) : ConditionWrite;

    public sealed record Updated(Condition View) : ConditionWrite;
}
