using RunView = Tcms.Http.Contract.TestRun;

namespace Tcms.Execution.Runs;

/// <summary>What a run write came to — the Java run services' <c>Outcome</c>s. <see cref="Name"/> is the span's <c>outcome</c>.</summary>
public abstract record RunWrite
{
    private RunWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record NotFound : RunWrite;

    public sealed record Forbidden : RunWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : RunWrite;

    /// <summary>The project runs approved cases only, and these are not.</summary>
    public sealed record Gated(string Message) : RunWrite;

    /// <summary>The run's own state refuses the move.</summary>
    public sealed record Refused(string Message) : RunWrite;

    public sealed record Created(RunView View) : RunWrite;

    /// <summary>The key had already made a run: that run, and no second checklist.</summary>
    public sealed record Replayed(RunView View) : RunWrite;

    /// <summary>Moved, or already in the state asked for.</summary>
    public sealed record Updated(RunView View) : RunWrite;
}
