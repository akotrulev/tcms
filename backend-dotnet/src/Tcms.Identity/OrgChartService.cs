using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using PersistedRole = Tcms.Identity.Persistence.Role;
using PersistedRoleScope = Tcms.Identity.Persistence.RoleScope;
using ProjectEntity = Tcms.Project.Persistence.Project;
using TeamEntity = Tcms.Identity.Persistence.Team;

namespace Tcms.Identity;

/// <summary>
/// The org chart — the Java <c>OrgChartService</c>. The people axis is the company's (every member but REMOVED, the
/// identity fields served to any member); the project axis is the reader's own (only projects they hold
/// <c>project:read</c> on, and no trace of the rest — no cell, no gap, no count). A cell is the role name the evaluator would
/// answer with, from the same <see cref="EffectiveRoleNames"/> rule (a grant naming the project replaces an inherited
/// role); <c>lastLoginAt</c> only to a reader holding <c>company:members</c>.
/// </summary>
internal sealed class OrgChartService(
    TcmsDbContext db, AdminDirectory directory, IPermissionCatalogue catalogue, ICompanyContext companyContext)
{
    public async Task<OrgChart> ChartForAsync(Guid callerId, CancellationToken cancellationToken)
    {
        var reach = await directory.ReachOfAsync(callerId, cancellationToken);
        if (!reach.ReadsCompany)
        {
            return new OrgChart([], [], [], []);
        }

        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var columns = await ColumnsAsync(reach, cancellationToken);
        var columnIds = columns.Select(column => column.Id).ToList();
        var teams = await directory.ListTeamsAsync(reach, cancellationToken);
        var present = await db.Set<CompanyMembership>().AsNoTracking()
            .Where(membership => membership.CompanyId == companyId && membership.Status != MembershipStatus.Removed)
            .ToListAsync(cancellationToken);
        if (present.Count == 0)
        {
            return new OrgChart(Gaps(columnIds, new Dictionary<Guid, HashSet<string>>()), [], columns, teams);
        }

        var people = present.Select(membership => membership.UserId).ToList();
        var effective = EffectiveRoleNames.Of(
            await db.ProjectRoleNamesAsync(companyId, people, cancellationToken),
            await db.InheritedRoleNamesAsync(companyId, people, cancellationToken));
        var chart = new ChartParts(
            effective,
            await CompanyRolesByPersonAsync(companyId, people, cancellationToken),
            await db.Set<TeamEntity>().AsNoTracking().ToDictionaryAsync(team => team.Id, team => new TeamRef(team.Id, team.Name), cancellationToken),
            (await db.Set<TeamMembership>().AsNoTracking().ToListAsync(cancellationToken)).ToLookup(membership => membership.UserId),
            await directory.PeopleByIdAsync(cancellationToken),
            await db.Set<AppUser>().AsNoTracking().Where(user => people.Contains(user.Id)).ToDictionaryAsync(user => user.Id, cancellationToken),
            columnIds,
            reach.CompanyWide);
        var rows = present
            .Select(chart.Row)
            .OrderBy(person => person.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new OrgChart(
            Gaps(columnIds, await HeldByActivePeopleAsync(companyId, present, chart.Accounts, columnIds, cancellationToken)),
            rows,
            columns,
            teams);
    }

    private async Task<IReadOnlyList<OrgChartProject>> ColumnsAsync(AdminReach reach, CancellationToken cancellationToken)
    {
        var visible = reach.VisibleProjects;
        var projects = await db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => visible.Contains(project.Id))
            .OrderBy(project => project.Name)
            .ThenBy(project => project.Id)
            .ToListAsync(cancellationToken);
        return projects.Select(project => new OrgChartProject(project.ArchivedAt is not null, project.Id, project.Key, project.Name)).ToList();
    }

    /// <summary>COMPANY-scope role names per person, sorted, never the membership baseline every member holds.</summary>
    private async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> CompanyRolesByPersonAsync(
        Guid companyId, IReadOnlyCollection<Guid> people, CancellationToken cancellationToken) =>
        (await db.CompanyRoleNamesAsync(companyId, people, cancellationToken))
            .Where(row => row.RoleId != PersistedRole.CompanyMemberId)
            .GroupBy(row => row.UserId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group.Select(row => row.RoleName).Distinct().Order(StringComparer.Ordinal).ToList());

    /// <summary>
    /// What the ACTIVE people with an active account hold on each column: their COMPANY roles everywhere, plus on each project
    /// either the grants naming it or, failing those, their inherited PROJECT roles. An invitee approves nothing yet.
    /// </summary>
    private async Task<Dictionary<Guid, HashSet<string>>> HeldByActivePeopleAsync(
        Guid companyId,
        IReadOnlyList<CompanyMembership> present,
        IReadOnlyDictionary<Guid, AppUser> accounts,
        IReadOnlyList<Guid> columnIds,
        CancellationToken cancellationToken)
    {
        var active = present
            .Where(membership => membership.Status == MembershipStatus.Active
                                 && accounts.GetValueOrDefault(membership.UserId) is { IsActive: true })
            .Select(membership => membership.UserId)
            .ToList();
        var held = new Dictionary<Guid, HashSet<string>>();
        if (active.Count == 0 || columnIds.Count == 0)
        {
            return held;
        }

        var onProject = (await db.HeldOnProjectsAsync(companyId, active, cancellationToken))
            .ToLookup(row => (row.UserId, row.ProjectId), row => row.PermissionKey);
        var companyWide = await db.HeldCompanyWideAsync(companyId, active, cancellationToken);
        var companyScope = companyWide.Where(row => row.RoleScope == PersistedRoleScope.Company)
            .ToLookup(row => row.UserId, row => row.PermissionKey);
        var inherited = companyWide.Where(row => row.RoleScope != PersistedRoleScope.Company)
            .ToLookup(row => row.UserId, row => row.PermissionKey);
        foreach (var projectId in columnIds)
        {
            var onThisProject = held[projectId] = [];
            foreach (var person in active)
            {
                onThisProject.UnionWith(companyScope[person]);
                var direct = onProject[(person, projectId)].ToList();
                onThisProject.UnionWith(direct.Count > 0 ? direct : inherited[person]);
            }
        }

        return held;
    }

    /// <summary>Every catalogue key nobody active holds on a column, sorted by key so two reads diff cleanly.</summary>
    private List<OrgChartGap> Gaps(IReadOnlyList<Guid> columnIds, IReadOnlyDictionary<Guid, HashSet<string>> heldByProject)
    {
        var keys = catalogue.Keys.Order(StringComparer.Ordinal).ToList();
        return columnIds
            .SelectMany(projectId => keys
                .Where(key => heldByProject.GetValueOrDefault(projectId)?.Contains(key) != true)
                .Select(key => new OrgChartGap(key, projectId)))
            .ToList();
    }

    /// <summary>Everything one chart's rows are assembled from, read once per request.</summary>
    private sealed record ChartParts(
        EffectiveRoleNames Effective,
        IReadOnlyDictionary<Guid, IReadOnlyList<string>> CompanyRoles,
        IReadOnlyDictionary<Guid, TeamRef> TeamsById,
        ILookup<Guid, TeamMembership> TeamMemberships,
        IReadOnlyDictionary<Guid, UserRef> People,
        IReadOnlyDictionary<Guid, AppUser> Accounts,
        IReadOnlyList<Guid> ColumnIds,
        bool Administers)
    {
        public OrgChartPerson Row(CompanyMembership membership)
        {
            var person = membership.UserId;
            var reference = People.GetValueOrDefault(person);
            var account = Accounts.GetValueOrDefault(person);
            return new OrgChartPerson(
                membership.AvatarUrl,
                CompanyRoles.GetValueOrDefault(person, []),
                reference?.DisplayName ?? membership.DisplayName,
                reference?.Email ?? account?.Email ?? string.Empty,
                person,
                Administers && account?.LastLoginAt is { } lastLogin ? new DateTimeOffset(lastLogin, TimeSpan.Zero) : null,
                TeamRefs(TeamMemberships[person].Where(membership => membership.IsLead)),
                Cells(person),
                ContractEnum.Parse<OrgChartPersonStatus>(AdminDirectory.StatusNameOf(membership, account)),
                TeamRefs(TeamMemberships[person]));
        }

        private List<OrgChartAssignment> Cells(Guid person) =>
            ColumnIds
                .Select(projectId => Effective.On(person, projectId) is { } roleName ? Cell(person, projectId, roleName) : null)
                .OfType<OrgChartAssignment>()
                .ToList();

        /// <summary>The arm and the name come from one grant: the winning named grant, or INHERITED when none names the project.</summary>
        private OrgChartAssignment Cell(Guid person, Guid projectId, string roleName)
        {
            if (Effective.NamedGrantOn(person, projectId) is not { } winner)
            {
                return new OrgChartAssignment(projectId, roleName, OrgChartAssignmentVia.INHERITED, null);
            }

            var via = ContractEnum.Parse<OrgChartAssignmentVia>(winner.Via);
            var viaTeam = via == OrgChartAssignmentVia.TEAM && winner.TeamId is { } teamId ? TeamsById.GetValueOrDefault(teamId) : null;
            return new OrgChartAssignment(projectId, roleName, via, viaTeam);
        }

        private List<TeamRef> TeamRefs(IEnumerable<TeamMembership> memberships) =>
            memberships
                .Select(membership => TeamsById.GetValueOrDefault(membership.TeamId))
                .OfType<TeamRef>()
                .OrderBy(team => team.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
    }
}
