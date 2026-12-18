using PlanView = Tcms.Http.Contract.TestPlan;

namespace Tcms.Execution.Plans;

/// <summary>What a plan write came to — the Java services' <c>Outcome</c>s. <see cref="Name"/> is the span's <c>outcome</c>.</summary>
internal abstract record PlanWrite
{
    private PlanWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    internal sealed record NotFound : PlanWrite;

    internal sealed record Forbidden : PlanWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : PlanWrite;

    internal sealed record Created(PlanView View) : PlanWrite;

    /// <summary>The key had already made a plan: that plan, and nothing was written.</summary>
    internal sealed record Replayed(PlanView View) : PlanWrite;
}
