using Tcms.Http.Contract;
using ExecutionView = Tcms.Http.Contract.TestExecution;

namespace Tcms.Execution.Executions;

/// <summary>What a write on a run's checklist came to — the Java services' <c>Outcome</c>s. <see cref="Name"/> is the span's <c>outcome</c>.</summary>
public abstract record ExecutionWrite
{
    private ExecutionWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record NotFound : ExecutionWrite;

    /// <summary><paramref name="Amending"/> says which act was refused: changing a verdict, or recording a first one.</summary>
    public sealed record Forbidden(bool Amending) : ExecutionWrite;

    /// <summary>The caller may submit results but not work a run by hand: ingestion is their door.</summary>
    public sealed record NotExecuting : ExecutionWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ExecutionWrite;

    /// <summary>Somebody else saved first: the <c>If-Match</c> sent, or the row read, is no longer the stored version.</summary>
    public sealed record Stale : ExecutionWrite;

    public sealed record RunClosed : ExecutionWrite;

    /// <summary>Written, or already as asked.</summary>
    public sealed record Updated(ExecutionView View) : ExecutionWrite;

    public sealed record BulkAssigned(ExecutionBulkResult Result) : ExecutionWrite;
}
