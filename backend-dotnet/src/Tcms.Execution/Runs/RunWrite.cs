using RunView = Tcms.Http.Contract.TestRun;

namespace Tcms.Execution.Runs;

/// <summary>What a run write came to — the Java run services' <c>Outcome</c>s. <see cref="Name"/> is the span's <c>outcome</c>.</summary>
internal abstract record RunWrite
{
    private RunWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    internal sealed record NotFound : RunWrite;

    internal sealed record Forbidden : RunWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : RunWrite;

    /// <summary>The project runs approved cases only, and these are not.</summary>
    internal sealed record Gated(string Message) : RunWrite;

    /// <summary>The run's own state refuses the move.</summary>
    internal sealed record Refused(string Message) : RunWrite;

    internal sealed record Created(RunView View) : RunWrite;

    /// <summary>The key had already made a run: that run, and no second checklist.</summary>
    internal sealed record Replayed(RunView View) : RunWrite;

    /// <summary>Moved, or already in the state asked for.</summary>
    internal sealed record Updated(RunView View) : RunWrite;
}
