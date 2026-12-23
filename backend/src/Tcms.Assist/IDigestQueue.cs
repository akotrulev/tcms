namespace Tcms.Assist;

/// <summary>The daily queue of project digests (plan 049): one pass over every company.</summary>
public interface IDigestQueue
{
    /// <returns>How many digest jobs the pass queued.</returns>
    Task<int> RunAsync(CancellationToken cancellationToken);
}
