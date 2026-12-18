using Microsoft.EntityFrameworkCore;
using PlanView = Tcms.Http.Contract.TestPlan;

namespace Tcms.Execution.Plans;

/// <summary>What a plan write came to — the Java services' <c>Outcome</c>s. <see cref="Name"/> is the span's <c>outcome</c>.</summary>
internal abstract record PlanWrite
{
    private PlanWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    /// <summary>The refusal a project gate answers with, or null when it let the caller through.</summary>
    public static PlanWrite? RefusedBy(ProjectScope.Gate gate) => gate switch
    {
        ProjectScope.Gate.Allowed => null,
        ProjectScope.Gate.Denied => new Forbidden(),
        _ => new NotFound(),
    };

    /// <summary>
    /// A write that lost the race on <c>lock_version</c> answers <see cref="Stale"/>; its transaction is rolled back as the
    /// exception leaves <paramref name="write"/>.
    /// </summary>
    public static async Task<PlanWrite> OrStaleAsync(Func<Task<PlanWrite>> write)
    {
        try
        {
            return await write();
        }
        catch (DbUpdateConcurrencyException)
        {
            return new Stale();
        }
    }

    internal sealed record NotFound : PlanWrite;

    internal sealed record Forbidden : PlanWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : PlanWrite;

    internal sealed record Created(PlanView View) : PlanWrite;

    /// <summary>The key had already made a plan: that plan, and nothing was written.</summary>
    internal sealed record Replayed(PlanView View) : PlanWrite;

    /// <summary>Changed, or already in the state asked for.</summary>
    internal sealed record Updated(PlanView View) : PlanWrite;

    /// <summary>Somebody else saved first: the <c>If-Match</c> sent, or the row read, is no longer the stored version.</summary>
    internal sealed record Stale : PlanWrite;

    /// <summary>The plan's own state refuses the write, with the sentence that says why.</summary>
    internal sealed record Refused(string Message) : PlanWrite;

    internal sealed record Deleted : PlanWrite;
}
