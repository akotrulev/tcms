namespace Tcms.Repository.Cases;

/// <summary>Creating a case. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface ICaseCreateService
{
    Task<CaseWrite> CreateAsync(
        Guid userId, Guid projectId, CaseRequest request, string? idempotencyKey, CancellationToken cancellationToken);
}
