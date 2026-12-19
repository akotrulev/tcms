namespace Tcms.Staffing;

/// <summary>A project's allocations. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IAllocationService
{
    Task<StaffingOutcome<Tcms.Http.Contract.Allocation>> CreateAsync(Guid userId, Guid projectId, AllocationBody body, CancellationToken cancellationToken);
}
