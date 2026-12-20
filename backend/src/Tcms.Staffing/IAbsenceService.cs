namespace Tcms.Staffing;

/// <summary>A person's absences. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IAbsenceService
{
    Task<StaffingOutcome<IReadOnlyList<Tcms.Http.Contract.Absence>>> ListAsync(Guid userId, Guid personId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken);

    Task<StaffingOutcome<Tcms.Http.Contract.Absence>> CreateAsync(Guid userId, Guid personId, AbsenceBody body, CancellationToken cancellationToken);
}
