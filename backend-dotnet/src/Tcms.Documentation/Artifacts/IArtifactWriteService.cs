namespace Tcms.Documentation.Artifacts;

/// <summary>Registering an artifact. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IArtifactWriteService
{
    Task<ArtifactWrite> CreateAsync(Guid userId, Guid projectId, ArtifactBody body, string? idempotencyKey, CancellationToken cancellationToken);
}
