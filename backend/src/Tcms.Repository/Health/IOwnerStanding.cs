namespace Tcms.Repository.Health;

/// <summary>The Java <c>OwnerStanding</c>: <c>orphaned</c>, a case whose owner is no longer a member of its company or whose account is deactivated.</summary>
public interface IOwnerStanding
{
    Task<int> RecomputeOrphanedAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
