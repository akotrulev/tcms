using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using Team = Tcms.Identity.Persistence.Team;

namespace Tcms.Identity;

/// <summary>The Java <c>IdentityTeamDirectory</c>: a team of another company is absent, never resolved.</summary>
internal sealed class IdentityTeamDirectory(TcmsDbContext db) : ITeamDirectory
{
    public async Task<IReadOnlyDictionary<Guid, TeamRef>> ResolveAsync(
        Guid companyId, IReadOnlyCollection<Guid> teamIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(teamIds);
        if (teamIds.Count == 0)
        {
            return new Dictionary<Guid, TeamRef>();
        }

        return await db.Set<Team>()
            .AsNoTracking()
            .Where(team => team.CompanyId == companyId && teamIds.Contains(team.Id))
            .ToDictionaryAsync(team => team.Id, team => new TeamRef(team.Id, team.Name), cancellationToken);
    }

    public async Task<TeamRef?> FindAsync(Guid companyId, Guid? teamId, CancellationToken cancellationToken)
    {
        if (teamId is null)
        {
            return null;
        }

        return await db.Set<Team>()
            .AsNoTracking()
            .Where(team => team.Id == teamId && team.CompanyId == companyId)
            .Select(team => new TeamRef(team.Id, team.Name))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
