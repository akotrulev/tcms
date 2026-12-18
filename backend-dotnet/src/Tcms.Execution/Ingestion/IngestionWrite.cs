using IngestionJobView = Tcms.Http.Contract.IngestionJob;

namespace Tcms.Execution.Ingestion;

/// <summary>What a posted report came to — the Java <c>IngestionService.Outcome</c>. <see cref="Name"/> is the span's <c>outcome</c>.</summary>
internal abstract record IngestionWrite
{
    private IngestionWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    /// <summary>Unreachable project, or a <c>runId</c> that is no live run of it.</summary>
    internal sealed record NotFound : IngestionWrite;

    internal sealed record Forbidden : IngestionWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : IngestionWrite;

    /// <summary>The named run has ended, so its results are frozen.</summary>
    internal sealed record RunClosed : IngestionWrite;

    /// <summary>Somebody recorded a result on the named run while this report was being written.</summary>
    internal sealed record Stale : IngestionWrite;

    /// <param name="Recorded">The results this post wrote, counted once it has committed.</param>
    internal sealed record Ingested(IngestionJobView View, int Recorded) : IngestionWrite;

    /// <summary>The key had already made a job: that job, and no second set of results.</summary>
    internal sealed record Replayed(IngestionJobView View) : IngestionWrite;
}
