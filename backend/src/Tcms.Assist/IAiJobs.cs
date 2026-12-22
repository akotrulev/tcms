namespace Tcms.Assist;

/// <summary>Queues AI work. Called in the company's scope, typically from a handler of an outbox event.</summary>
public interface IAiJobs
{
    /// <summary>
    /// Stores a <c>PENDING</c> job and answers its id, or the id of the open job of the same project and kind that already
    /// holds <see cref="AiJobRequest.DedupeKey"/>. Joins the caller's transaction when there is one.
    /// </summary>
    /// <exception cref="ArgumentException">The kind is not registered.</exception>
    Task<Guid> EnqueueAsync(AiJobRequest request, CancellationToken cancellationToken);
}
