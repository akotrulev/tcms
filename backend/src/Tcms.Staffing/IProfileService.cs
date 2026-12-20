namespace Tcms.Staffing;

/// <summary>Staffing profiles and the skill vocabulary. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IProfileService
{
    Task<StaffingOutcome<Tcms.Http.Contract.PersonProfile>> PutProfileAsync(Guid userId, Guid personId, PersonProfileBody body, CancellationToken cancellationToken);

    Task<StaffingOutcome<IReadOnlyList<Tcms.Http.Contract.Skill>>> PutSkillsAsync(Guid userId, Guid personId, PersonSkillsBody body, CancellationToken cancellationToken);

    Task<StaffingOutcome<IReadOnlyList<Tcms.Http.Contract.Skill>>> ListSkillsAsync(Guid userId, CancellationToken cancellationToken);

    Task<StaffingOutcome<Tcms.Http.Contract.Skill>> CreateSkillAsync(Guid userId, SkillBody body, CancellationToken cancellationToken);
}
