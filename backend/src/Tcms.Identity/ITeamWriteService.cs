using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>Creating a team and staffing it. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface ITeamWriteService
{
    Task<TeamWrite> CreateAsync(Guid callerId, TeamInput input, CancellationToken cancellationToken);

    Task<TeamWrite> PutMemberAsync(Guid callerId, Guid teamId, Guid userId, bool? lead, CancellationToken cancellationToken);
}
