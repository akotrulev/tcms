using Tcms.Http.Contract;
using ExecutionView = Tcms.Http.Contract.TestExecution;

namespace Tcms.Execution.Executions;

/// <summary>What a write on a run's checklist came to — the Java services' <c>Outcome</c>s. <see cref="Name"/> is the span's <c>outcome</c>.</summary>
internal abstract record ExecutionWrite
{
    private ExecutionWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    internal sealed record NotFound : ExecutionWrite;

    /// <summary><paramref name="Amending"/> says which act was refused: changing a verdict, or recording a first one.</summary>
    internal sealed record Forbidden(bool Amending) : ExecutionWrite;

    /// <summary>The caller may submit results but not work a run by hand: ingestion is their door.</summary>
    internal sealed record NotExecuting : ExecutionWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ExecutionWrite;

    /// <summary>Somebody else saved first: the <c>If-Match</c> sent, or the row read, is no longer the stored version.</summary>
    internal sealed record Stale : ExecutionWrite;

    internal sealed record RunClosed : ExecutionWrite;

    /// <summary>Written, or already as asked.</summary>
    internal sealed record Updated(ExecutionView View) : ExecutionWrite;

    internal sealed record BulkAssigned(ExecutionBulkResult Result) : ExecutionWrite;
}
