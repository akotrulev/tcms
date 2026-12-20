using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using PersistedRole = Tcms.Identity.Persistence.Role;
using PersistedUserStatus = Tcms.Identity.Persistence.UserStatus;
using ProjectEntity = Tcms.Project.Persistence.Project;
using RoleView = Tcms.Http.Contract.Role;
using TeamEntity = Tcms.Identity.Persistence.Team;
using TeamView = Tcms.Http.Contract.Team;
using WireRoleAssignment = Tcms.Http.Contract.RoleAssignment;
using WireRoleScope = Tcms.Http.Contract.RoleScope;
using WireUserStatus = Tcms.Http.Contract.UserStatus;

namespace Tcms.Identity;

/// <summary>
/// The admin read surface — who is in this company, what the roles mean and who holds which — the Java
/// <c>AdminDirectoryService</c>. Every list is a company directory: people are driven
/// from <c>company_membership</c>, which is policed, and <c>app_user</c> is read only for ids a membership produced.
/// </summary>
/// <remarks>
/// A caller without <c>company:read</c> at COMPANY scope gets an empty list rather than a 403: the contract declares only
/// 200 on these reads, and the gate is all but unfailable — a non-member cannot open a session on the company.
/// </remarks>
internal sealed class AdminDirectory(TcmsDbContext db, IPermissionEvaluator permissions, ICompanyContext companyContext) : IAdminDirectory
{
    public const string ReadCompany = "company:read";
    public const string ManageCompanyMembers = "company:members";
    public const string ManageProjectMembers = "project:members";
    private const string ManageTeams = "company:teams";
    private const string IssueTokens = "token:issue";
    private const string ReadProject = "project:read";

    /// <remarks>
    /// <c>company:read</c> is asked at COMPANY scope, never as "held on any project": a PROJECT-scope Member grant carries
    /// it in the catalogue and must not answer it company-wide. One evaluation per project, as in the Java: a company
    /// holds a handful of whole products, and a second resolution path beside the evaluator is the bug class to avoid.
    /// </remarks>
    public async Task<AdminReach> ReachOfAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyTerm = await permissions.EvaluateCompanyWideAsync(userId, cancellationToken);
        var visible = new List<Guid>();
        var staffable = new List<Guid>();
        foreach (var projectId in await ProjectIdsByNameAsync(cancellationToken))
        {
            var held = await permissions.EvaluateAsync(userId, projectId, cancellationToken);
            if (held.Has(ReadProject))
            {
                visible.Add(projectId);
            }

            if (held.Has(ManageProjectMembers))
            {
                staffable.Add(projectId);
            }
        }

        return new AdminReach(
            visible,
            staffable,
            companyTerm.Has(ManageCompanyMembers),
            companyTerm.Has(ManageTeams),
            companyTerm.Has(IssueTokens),
            companyTerm.Has(IdentityProviderService.ManageIdp),
            companyTerm.Has(ReadCompany));
    }

    /// <summary>
    /// The people in this company, by display name. REMOVED is absent; INVITED reads INVITED whatever the account says;
    /// otherwise the account's own status, so a deactivated account reads DEACTIVATED.
    /// </summary>
    public async Task<IReadOnlyList<User>> ListUsersAsync(Guid callerId, CancellationToken cancellationToken)
    {
        var reach = await ReachOfAsync(callerId, cancellationToken);
        if (!reach.ReadsCompany)
        {
            return [];
        }

        var present = await db.Set<CompanyMembership>().AsNoTracking()
            .Where(membership => membership.CompanyId == CompanyId && membership.Status != MembershipStatus.Removed)
            .ToListAsync(cancellationToken);
        if (present.Count == 0)
        {
            return [];
        }

        var accounts = await AccountsAsync(present.Select(membership => membership.UserId).ToList(), cancellationToken);
        var teamNames = await TeamNamesByUserAsync(cancellationToken);
        return present
            .Select(membership => Assemble(membership, accounts.GetValueOrDefault(membership.UserId), reach.CompanyWide, teamNames))
            .OrderBy(user => user.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>One person, assembled exactly as <see cref="ListUsersAsync"/> assembles the list — for the invite's answer.</summary>
    /// <param name="administers">The caller's <c>company:members</c> verdict, already computed by the gate that let them write.</param>
    public async Task<User> UserViewOfAsync(CompanyMembership membership, bool administers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(membership);
        var account = await db.Set<AppUser>().AsNoTracking().SingleOrDefaultAsync(user => user.Id == membership.UserId, cancellationToken);
        return Assemble(membership, account, administers, await TeamNamesByUserAsync(cancellationToken));
    }

    /// <summary>The org chart's teams, by name, with each team's people and the projects its grants reach that the caller sees.</summary>
    public async Task<IReadOnlyList<TeamView>> ListTeamsAsync(Guid callerId, CancellationToken cancellationToken)
    {
        var reach = await ReachOfAsync(callerId, cancellationToken);
        return reach.ReadsCompany ? await ListTeamsAsync(reach, cancellationToken) : [];
    }

    /// <summary>The teams for a caller whose reach is already known — the org chart's, which computed it for its own gate.</summary>
    public async Task<IReadOnlyList<TeamView>> ListTeamsAsync(AdminReach reach, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reach);
        var teams = await db.Set<TeamEntity>().AsNoTracking().OrderBy(team => team.Name).ThenBy(team => team.Id).ToListAsync(cancellationToken);
        return await RenderTeamsAsync(reach, teams, cancellationToken);
    }

    /// <summary>
    /// One team, rendered exactly as the list renders it — what the team writes answer with, so a create cannot drift from
    /// the list the client refetches.
    /// </summary>
    /// <param name="reach">The caller's reach, already computed by the write's own gate.</param>
    public async Task<TeamView> TeamViewOfAsync(AdminReach reach, TeamEntity team, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reach);
        ArgumentNullException.ThrowIfNull(team);
        return (await RenderTeamsAsync(reach, [team], cancellationToken))[0];
    }

    /// <summary>The built-in roles with their permissions expanded, to a reader of the company.</summary>
    public async Task<IReadOnlyList<RoleView>> ListRolesAsync(Guid callerId, CancellationToken cancellationToken) =>
        (await ReachOfAsync(callerId, cancellationToken)).ReadsCompany ? await RoleCatalogueAsync(cancellationToken) : [];

    /// <summary>
    /// The catalogue, ungated, by name. <see cref="PersistedRole.CompanyMemberId"/> is left out: the baseline is a consequence
    /// of joining, never chosen and never revocable, and its name is not in the contract's closed <c>RoleName</c>. Agent stays:
    /// the token-issue form is the one place it is chosen, so this is not filtered on <c>assignable</c>.
    /// </summary>
    public async Task<IReadOnlyList<RoleView>> RoleCatalogueAsync(CancellationToken cancellationToken)
    {
        var keysByRole = (await db.RolePermissionsAsync(cancellationToken))
            .GroupBy(row => row.RoleId)
            .ToDictionary(group => group.Key, group => group.Select(row => ContractEnum.Parse<PermissionKey>(row.PermissionKey)).ToList());
        var roles = await db.Set<PersistedRole>().AsNoTracking()
            .Where(role => role.Id != PersistedRole.CompanyMemberId)
            .OrderBy(role => role.Name)
            .ToListAsync(cancellationToken);
        return roles
            .Select(role => new RoleView(
                role.Assignable,
                role.BuiltIn,
                role.Description ?? string.Empty,
                role.Id,
                ContractEnum.Parse<RoleName>(role.Name),
                keysByRole.GetValueOrDefault(role.Id, []),
                ContractEnum.Parse<WireRoleScope>(role.Scope)))
            .ToList();
    }

    /// <summary>
    /// The grants this caller may read (<see cref="AdminReach.MayReadGrant"/>, which is wider than what they may revoke),
    /// newest first. Never the membership baseline, and none of a person removed from the company: the row stays and reaches
    /// nothing. A <paramref name="projectId"/> they cannot read answers <c>[]</c>.
    /// </summary>
    public async Task<IReadOnlyList<WireRoleAssignment>> ListRoleAssignmentsAsync(
        Guid callerId, Guid? projectId, CancellationToken cancellationToken)
    {
        var reach = await ReachOfAsync(callerId, cancellationToken);
        if (!reach.ReadsCompany)
        {
            return [];
        }

        var companyId = CompanyId;
        var removed = db.Set<CompanyMembership>()
            .Where(membership => membership.CompanyId == companyId && membership.Status == MembershipStatus.Removed);
        var grants = await db.Set<Persistence.RoleAssignment>().AsNoTracking()
            .Where(grant => projectId == null || grant.ProjectId == projectId)
            .Where(grant => grant.RoleId != PersistedRole.CompanyMemberId)
            .Where(grant => !removed.Any(membership => membership.UserId == grant.UserId))
            .OrderByDescending(grant => grant.GrantedAt)
            .ThenByDescending(grant => grant.Id)
            .ToListAsync(cancellationToken);
        var rendering = await RenderingAsync(reach, cancellationToken);
        return grants.Where(grant => reach.MayReadGrant(grant.ProjectId)).Select(rendering.View).ToList();
    }

    /// <summary>One grant, rendered for the caller who just made or found it — the write path's assembler.</summary>
    public async Task<WireRoleAssignment> ViewOfAsync(Persistence.RoleAssignment grant, Guid callerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(grant);
        var rendering = await RenderingAsync(await ReachOfAsync(callerId, cancellationToken), cancellationToken);
        return rendering.View(grant);
    }

    /// <summary>
    /// Everyone in this company, REMOVED included, keyed by id — the membership's display name (§6u), the account's email,
    /// the membership's avatar. REMOVED stays so an offboarded actor keeps their name in the history they made.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, UserRef>> PeopleByIdAsync(CancellationToken cancellationToken)
    {
        var memberships = await db.Set<CompanyMembership>().AsNoTracking()
            .Where(membership => membership.CompanyId == CompanyId)
            .ToListAsync(cancellationToken);
        if (memberships.Count == 0)
        {
            return new Dictionary<Guid, UserRef>();
        }

        var accounts = await AccountsAsync(memberships.Select(membership => membership.UserId).ToList(), cancellationToken);
        return memberships.ToDictionary(
            membership => membership.UserId,
            membership => new UserRef(
                membership.AvatarUrl,
                membership.DisplayName,
                accounts.GetValueOrDefault(membership.UserId)?.Email ?? string.Empty,
                membership.UserId));
    }

    /// <summary>Which of a person's two statuses is on the wire — see <see cref="ListUsersAsync"/>.</summary>
    internal static WireUserStatus StatusOf(CompanyMembership membership, AppUser? account) =>
        ContractEnum.Parse<WireUserStatus>(StatusNameOf(membership, account));

    /// <summary>
    /// <see cref="StatusOf"/>'s answer as its wire name, for the org chart's own status enum: one rule, so whether an invitee
    /// reads INVITED cannot depend on which screen asked.
    /// </summary>
    internal static string StatusNameOf(CompanyMembership membership, AppUser? account)
    {
        ArgumentNullException.ThrowIfNull(membership);
        return membership.Status == MembershipStatus.Invited
            ? MembershipStatus.Invited
            : account?.Status ?? PersistedUserStatus.Deactivated;
    }

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private static User Assemble(
        CompanyMembership membership, AppUser? account, bool administers, IReadOnlyDictionary<Guid, IReadOnlyList<string>> teamNames) =>
        new(
            membership.AvatarUrl,
            membership.DisplayName,
            account?.Email ?? string.Empty,
            membership.UserId,
            administers && account?.LastLoginAt is { } lastLogin ? new DateTimeOffset(lastLogin, TimeSpan.Zero) : null,
            StatusOf(membership, account),
            teamNames.GetValueOrDefault(membership.UserId, []));

    private async Task<RoleAssignmentRendering> RenderingAsync(AdminReach reach, CancellationToken cancellationToken) =>
        new(
            reach,
            (await RoleCatalogueAsync(cancellationToken)).ToDictionary(role => role.Id),
            await PeopleByIdAsync(cancellationToken),
            await db.Set<TeamEntity>().AsNoTracking().ToDictionaryAsync(team => team.Id, team => team.Name, cancellationToken),
            await db.Set<ProjectEntity>().AsNoTracking().ToDictionaryAsync(project => project.Id, project => project.Name, cancellationToken));

    /// <summary>
    /// Leads and members by display name, from the one people map; a team's projects are its PROJECT-scope grants, newest
    /// first, on projects the caller holds <c>project:read</c> on — a company-wide team grant names no project.
    /// </summary>
    private async Task<IReadOnlyList<TeamView>> RenderTeamsAsync(
        AdminReach reach, IReadOnlyList<TeamEntity> subjects, CancellationToken cancellationToken)
    {
        var projectNames = await db.Set<ProjectEntity>().AsNoTracking()
            .ToDictionaryAsync(project => project.Id, project => project.Name, cancellationToken);
        var roleNames = await db.Set<PersistedRole>().AsNoTracking()
            .ToDictionaryAsync(role => role.Id, role => role.Name, cancellationToken);
        var people = await PeopleByIdAsync(cancellationToken);
        var membersByTeam = (await db.Set<TeamMembership>().AsNoTracking().ToListAsync(cancellationToken))
            .ToLookup(membership => membership.TeamId);
        var grantsByTeam = (await db.Set<Persistence.RoleAssignment>().AsNoTracking()
                .Where(grant => grant.TeamId != null)
                .OrderByDescending(grant => grant.GrantedAt)
                .ThenByDescending(grant => grant.Id)
                .ToListAsync(cancellationToken))
            .ToLookup(grant => grant.TeamId);
        return subjects
            .Select(team => new TeamView(
                team.Description,
                team.Id,
                Refs(membersByTeam[team.Id].Where(membership => membership.IsLead), people),
                Refs(membersByTeam[team.Id], people),
                team.Name,
                team.ParentTeamId,
                grantsByTeam[team.Id]
                    .Select(grant => grant.ProjectId is { } projectId && reach.MaySee(projectId)
                        ? new Projects(projectId, projectNames[projectId], roleNames[grant.RoleId])
                        : null)
                    .OfType<Projects>()
                    .ToList()))
            .ToList();
    }

    private static IReadOnlyList<UserRef> Refs(IEnumerable<TeamMembership> memberships, IReadOnlyDictionary<Guid, UserRef> people) =>
        memberships
            .Select(membership => people.GetValueOrDefault(membership.UserId))
            .OfType<UserRef>()
            .OrderBy(person => person.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private Task<List<Guid>> ProjectIdsByNameAsync(CancellationToken cancellationToken) =>
        db.Set<ProjectEntity>()
            .AsNoTracking()
            .OrderBy(project => project.Name)
            .ThenBy(project => project.Id)
            .Select(project => project.Id)
            .ToListAsync(cancellationToken);

    /// <summary>The accounts of ids a company membership produced — never ids from a request.</summary>
    private Task<Dictionary<Guid, AppUser>> AccountsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken) =>
        db.Set<AppUser>().AsNoTracking().Where(user => userIds.Contains(user.Id)).ToDictionaryAsync(user => user.Id, cancellationToken);

    /// <summary>Team names per user, sorted, so the directory's Teams column is stable between requests.</summary>
    private async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> TeamNamesByUserAsync(CancellationToken cancellationToken)
    {
        var rows = await (
                from membership in db.Set<TeamMembership>().AsNoTracking()
                join team in db.Set<TeamEntity>().AsNoTracking() on membership.TeamId equals team.Id
                select new { membership.UserId, team.Name })
            .ToListAsync(cancellationToken);
        return rows
            .GroupBy(row => row.UserId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group.Select(row => row.Name).Distinct().Order(StringComparer.Ordinal).ToList());
    }
}
