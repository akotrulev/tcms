namespace Tcms.Assist;

/// <summary>
/// One sort of AI work (plan 039). A later feature adds one by implementing this, registering it scoped beside
/// <c>AddTcmsAssist()</c>'s own, and enqueuing through <see cref="IAiJobs"/>.
/// </summary>
public interface IAiJobKind
{
    /// <summary>The value of <c>ai_job.kind</c>.</summary>
    string Name { get; }

    /// <summary>What the work is called in the list, fixed at enqueue unless the request names its own; at most 200 characters.</summary>
    string Title { get; }

    /// <summary>The MCP tools a run of this kind may call.</summary>
    IReadOnlyList<string> Tools { get; }

    /// <summary>What the model is told to do, written when the job is claimed.</summary>
    string Instructions(AiJobSubject subject);

    /// <summary>
    /// What happens when a job ends <c>DONE</c>, <c>FAILED</c> or <c>CANCELLED</c>. Runs inside the transaction that ends it,
    /// so what it writes commits with the job; a <c>FAILED</c> job a Member retries ends again.
    /// </summary>
    Task EndedAsync(AiJobEnd end, CancellationToken cancellationToken);
}
