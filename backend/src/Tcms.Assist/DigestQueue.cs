namespace Tcms.Assist;

/// <summary>Declared ahead of its behaviour (plan 049 B1): plan 049 B6 writes the pass.</summary>
internal sealed class DigestQueue : IDigestQueue
{
    public Task<int> RunAsync(CancellationToken cancellationToken) =>
        throw new NotImplementedException("The daily digest queue is not implemented yet (plan 049 B6).");
}
