using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Identity.Persistence;
using Tcms.Tenancy.Persistence;
using TeamEntity = Tcms.Identity.Persistence.Team;

namespace Tcms.Auth;

/// <summary>
/// Assembles the contract's <see cref="CurrentUser"/> — the Java <c>CurrentUserService</c>. The name comes from the
/// <em>company's</em> membership, never the account (§6u: a contractor may be named differently by each client); the
/// account's canonical name is the fallback only where no membership can be read.
/// </summary>
/// <remarks>
/// The membership and the teams are company-owned, so they are read through the scope's company filter and RLS. At
/// sign-in the scope is the instance, so they read nothing and the answer carries the canonical name and no teams — what
/// the Java answered from the same cause (plan 026 Q1's finding; the cutover decides it).
/// </remarks>
internal sealed class CurrentUserService(IAppUserRepository users, TcmsDbContext db)
{
    /// <param name="companyId">The session's company, or null for an operator who belongs to none.</param>
    public async Task<CurrentUser> DescribeAsync(Guid userId, Guid? companyId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken) ?? throw new InvalidOperationException(
            $"Authenticated user {userId} does not exist. A session outliving its account means deletion happened somewhere "
            + "that should only deactivate.");
        var systemAdmin = await db.Set<InstanceRoleAssignment>().AnyAsync(grant => grant.UserId == userId, cancellationToken);
        if (companyId is not { } company)
        {
            return new CurrentUser(null, user.CanonicalName, user.Email, user.PasswordHash is not null, user.Id, systemAdmin, []);
        }

        var membership = await db.Set<CompanyMembership>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.CompanyId == company && row.UserId == userId, cancellationToken);
        return new CurrentUser(
            membership?.AvatarUrl,
            membership?.DisplayName ?? user.CanonicalName,
            user.Email,
            user.PasswordHash is not null,
            user.Id,
            systemAdmin,
            await TeamsOfAsync(userId, cancellationToken));
    }

    /// <summary>The caller's teams in the scope's company, scoped by the filter rather than a predicate here.</summary>
    private async Task<IReadOnlyList<TeamRef>> TeamsOfAsync(Guid userId, CancellationToken cancellationToken)
    {
        var teamIds = db.Set<TeamMembership>().Where(membership => membership.UserId == userId).Select(membership => membership.TeamId);
        var teams = await db.Set<TeamEntity>().AsNoTracking()
            .Where(team => teamIds.Contains(team.Id))
            .Select(team => new TeamRef(team.Id, team.Name))
            .ToListAsync(cancellationToken);
        return [.. teams.OrderBy(team => team.Name, StringComparer.OrdinalIgnoreCase)];
    }
}
