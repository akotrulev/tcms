using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

/// <summary>
/// The Java <c>RoleAssignmentRepository</c>'s and <c>InstanceRoleAssignmentRepository</c>'s native queries that the
/// evaluator and the role names read. Each joins <c>role_permission</c>, which has no mapping (a reference join table),
/// so each is raw SQL with the Java text kept — the aliases quoted to the record's property names — and parameterized
/// by interpolation.
/// </summary>
/// <remarks>
/// Every company-owned table here is also under <c>FORCE ROW LEVEL SECURITY</c>, so the explicit <c>company_id</c>
/// predicates are the application layer and the policy the backstop, as in the Java. A team grant reaches a user
/// through <c>team_membership</c> in the same company only.
/// </remarks>
internal static class RoleAssignmentQueries
{
    /// <summary>
    /// What one role confers, unqualified by any grant — an API token's ceiling (plan 026 D23).
    /// backend/src/main/java/com/tcms/identity/RoleRepository.java:60
    /// </summary>
    public static Task<List<HeldPermissionRow>> RoleHeldPermissionsAsync(
        this TcmsDbContext db, Guid roleId, CancellationToken cancellationToken) =>
        db.Database.SqlQuery<HeldPermissionRow>($"""
            SELECT DISTINCT permission_key AS "PermissionKey",
                            qualifier      AS "Qualifier"
              FROM role_permission
             WHERE role_id = {roleId}
            """).ToListAsync(cancellationToken);

    /// <summary>
    /// Every key every role confers, by key — the role catalogue's expansion.
    /// backend/src/main/java/com/tcms/identity/RoleRepository.java:40
    /// </summary>
    public static Task<List<RolePermissionRow>> RolePermissionsAsync(this TcmsDbContext db, CancellationToken cancellationToken) =>
        db.Database.SqlQuery<RolePermissionRow>($"""
            SELECT role_id AS "RoleId", permission_key AS "PermissionKey"
              FROM role_permission
             ORDER BY permission_key
            """).ToListAsync(cancellationToken);

    /// <summary>
    /// At most three people in <paramref name="companyId"/> holding <paramref name="permission"/>, directly or through a team,
    /// most reachable first (a company-wide grant before a project one); REMOVED members are nobody to ask.
    /// backend/src/main/java/com/tcms/identity/RoleAssignmentRepository.java:181
    /// </summary>
    public static Task<List<Guid>> GranteesAsync(
        this TcmsDbContext db, Guid companyId, string permission, CancellationToken cancellationToken) =>
        db.Database.SqlQuery<Guid>($"""
            SELECT u.user_id AS "Value"
              FROM (
                    SELECT ra.user_id AS user_id,
                           MIN(CASE WHEN ra.project_id IS NULL THEN 0 ELSE 1 END) AS reach
                      FROM role_assignment ra
                      JOIN role_permission rp ON rp.role_id = ra.role_id
                     WHERE ra.company_id = {companyId}
                       AND rp.permission_key = {permission}
                       AND ra.user_id IS NOT NULL
                     GROUP BY ra.user_id
                     UNION ALL
                    SELECT tm.user_id AS user_id,
                           MIN(CASE WHEN ra.project_id IS NULL THEN 0 ELSE 1 END) AS reach
                      FROM role_assignment ra
                      JOIN role_permission rp ON rp.role_id = ra.role_id
                      JOIN team_membership tm ON tm.team_id = ra.team_id
                                             AND tm.company_id = ra.company_id
                     WHERE ra.company_id = {companyId}
                       AND rp.permission_key = {permission}
                       AND ra.team_id IS NOT NULL
                     GROUP BY tm.user_id
                   ) u
              JOIN company_membership cm ON cm.user_id = u.user_id
                                        AND cm.company_id = {companyId}
                                        AND cm.status <> 'REMOVED'
             GROUP BY u.user_id
             ORDER BY MIN(u.reach), u.user_id
             LIMIT 3
            """).ToListAsync(cancellationToken);

    /// <summary>The SYSTEM term of <paramref name="userIds"/>. backend/src/main/java/com/tcms/identity/InstanceRoleAssignmentRepository.java:38</summary>
    public static Task<List<UserHeldPermissionRow>> SystemHeldPermissionsAsync(
        this TcmsDbContext db, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        var users = userIds.ToArray();
        return db.Database.SqlQuery<UserHeldPermissionRow>($"""
            SELECT DISTINCT ira.user_id     AS "UserId",
                            'SYSTEM'        AS "Scope",
                            rp.permission_key AS "PermissionKey",
                            rp.qualifier      AS "Qualifier"
              FROM instance_role_assignment ira
              JOIN role_permission rp ON rp.role_id = ira.role_id
             WHERE ira.user_id = ANY({users})
            """).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The PROJECT term where a grant names the project, for each of <paramref name="userIds"/> on each of
    /// <paramref name="projectIds"/>, direct and through their teams (roles spec §A1.1: such a grant replaces the inherited
    /// role). The <c>LEFT JOIN</c> keeps a grant of a role that confers nothing, which replaces it too. Served by
    /// <c>role_assignment_user_idx</c>, <c>role_assignment_team_idx</c> and <c>team_membership_user_idx</c>.
    /// backend/src/main/java/com/tcms/identity/RoleAssignmentRepository.java:63 and :230
    /// </summary>
    public static Task<List<ProjectHeldPermissionRow>> ProjectScopedHeldPermissionsAsync(
        this TcmsDbContext db,
        Guid companyId,
        IReadOnlyCollection<Guid> userIds,
        IReadOnlyCollection<Guid> projectIds,
        CancellationToken cancellationToken)
    {
        var users = userIds.ToArray();
        var projects = projectIds.ToArray();
        return db.Database.SqlQuery<ProjectHeldPermissionRow>($"""
            SELECT ra.user_id        AS "UserId",
                   ra.project_id     AS "ProjectId",
                   rp.permission_key AS "PermissionKey",
                   rp.qualifier      AS "Qualifier"
              FROM role_assignment ra
              LEFT JOIN role_permission rp ON rp.role_id = ra.role_id
             WHERE ra.company_id = {companyId}
               AND ra.project_id = ANY({projects})
               AND ra.user_id = ANY({users})
             UNION
            SELECT tm.user_id        AS "UserId",
                   ra.project_id     AS "ProjectId",
                   rp.permission_key AS "PermissionKey",
                   rp.qualifier      AS "Qualifier"
              FROM role_assignment ra
              JOIN team_membership tm ON tm.team_id = ra.team_id
                                     AND tm.company_id = {companyId}
              LEFT JOIN role_permission rp ON rp.role_id = ra.role_id
             WHERE ra.company_id = {companyId}
               AND ra.project_id = ANY({projects})
               AND tm.user_id = ANY({users})
            """).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The company-wide grants of <paramref name="userIds"/>, direct and through their teams, each with its role's scope:
    /// a COMPANY role is the COMPANY term, never overridden by a project grant, and a PROJECT role is what every project
    /// inherits. backend/src/main/java/com/tcms/identity/RoleAssignmentRepository.java:105 and :140
    /// </summary>
    public static Task<List<UserHeldPermissionRow>> CompanyWideHeldPermissionsAsync(
        this TcmsDbContext db, Guid companyId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        var users = userIds.ToArray();
        return db.Database.SqlQuery<UserHeldPermissionRow>($"""
            SELECT ra.user_id        AS "UserId",
                   r.scope           AS "Scope",
                   rp.permission_key AS "PermissionKey",
                   rp.qualifier      AS "Qualifier"
              FROM role_assignment ra
              JOIN role r ON r.id = ra.role_id
              JOIN role_permission rp ON rp.role_id = ra.role_id
             WHERE ra.company_id = {companyId}
               AND ra.project_id IS NULL
               AND r.scope IN ('COMPANY', 'PROJECT')
               AND ra.user_id = ANY({users})
             UNION
            SELECT tm.user_id        AS "UserId",
                   r.scope           AS "Scope",
                   rp.permission_key AS "PermissionKey",
                   rp.qualifier      AS "Qualifier"
              FROM role_assignment ra
              JOIN role r ON r.id = ra.role_id
              JOIN role_permission rp ON rp.role_id = ra.role_id
              JOIN team_membership tm ON tm.team_id = ra.team_id
                                     AND tm.company_id = {companyId}
             WHERE ra.company_id = {companyId}
               AND ra.project_id IS NULL
               AND r.scope IN ('COMPANY', 'PROJECT')
               AND tm.user_id = ANY({users})
            """).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Every grant naming a project that reaches <paramref name="userIds"/>, directly or through a team, with its role's
    /// strength. backend/src/main/java/com/tcms/identity/RoleAssignmentRepository.java:302 (<c>IN (:userIds)</c> is
    /// <c>= ANY(…)</c> over one array parameter).
    /// </summary>
    public static Task<List<ProjectRoleName>> ProjectRoleNamesAsync(
        this TcmsDbContext db, Guid companyId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        var users = userIds.ToArray();
        return db.Database.SqlQuery<ProjectRoleName>($"""
            SELECT ra.user_id    AS "UserId",
                   ra.project_id AS "ProjectId",
                   r.name        AS "RoleName",
                   (SELECT COUNT(*) FROM role_permission rp
                     WHERE rp.role_id = ra.role_id) AS "PermissionCount",
                   'DIRECT'      AS "Via",
                   CAST(NULL AS uuid) AS "TeamId"
              FROM role_assignment ra
              JOIN role r ON r.id = ra.role_id
             WHERE ra.company_id = {companyId}
               AND ra.project_id IS NOT NULL
               AND ra.user_id = ANY({users})
             UNION ALL
            SELECT tm.user_id    AS "UserId",
                   ra.project_id AS "ProjectId",
                   r.name        AS "RoleName",
                   (SELECT COUNT(*) FROM role_permission rp
                     WHERE rp.role_id = ra.role_id) AS "PermissionCount",
                   'TEAM'        AS "Via",
                   ra.team_id    AS "TeamId"
              FROM role_assignment ra
              JOIN role r ON r.id = ra.role_id
              JOIN team_membership tm ON tm.team_id = ra.team_id
                                     AND tm.company_id = {companyId}
             WHERE ra.company_id = {companyId}
               AND ra.project_id IS NOT NULL
               AND tm.user_id = ANY({users})
            """).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Every company-wide grant of a PROJECT-scope role that reaches <paramref name="userIds"/>.
    /// backend/src/main/java/com/tcms/identity/RoleAssignmentRepository.java:362
    /// </summary>
    public static Task<List<InheritedRoleName>> InheritedRoleNamesAsync(
        this TcmsDbContext db, Guid companyId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        var users = userIds.ToArray();
        return db.Database.SqlQuery<InheritedRoleName>($"""
            SELECT ra.user_id AS "UserId",
                   r.name     AS "RoleName",
                   (SELECT COUNT(*) FROM role_permission rp
                     WHERE rp.role_id = ra.role_id) AS "PermissionCount"
              FROM role_assignment ra
              JOIN role r ON r.id = ra.role_id
             WHERE ra.company_id = {companyId}
               AND ra.project_id IS NULL
               AND r.scope = 'PROJECT'
               AND ra.user_id = ANY({users})
             UNION ALL
            SELECT tm.user_id AS "UserId",
                   r.name     AS "RoleName",
                   (SELECT COUNT(*) FROM role_permission rp
                     WHERE rp.role_id = ra.role_id) AS "PermissionCount"
              FROM role_assignment ra
              JOIN role r ON r.id = ra.role_id
              JOIN team_membership tm ON tm.team_id = ra.team_id
                                     AND tm.company_id = {companyId}
             WHERE ra.company_id = {companyId}
               AND ra.project_id IS NULL
               AND r.scope = 'PROJECT'
               AND tm.user_id = ANY({users})
            """).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The COMPANY-scope role names of <paramref name="userIds"/>, direct and through their teams — the org chart's
    /// <c>companyRoles</c> (RoleAssignmentRepository.java:415, SQL kept). The membership baseline is filtered by the caller.
    /// </summary>
    public static Task<List<CompanyRoleName>> CompanyRoleNamesAsync(
        this TcmsDbContext db, Guid companyId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        var users = userIds.ToArray();
        return db.Database.SqlQuery<CompanyRoleName>($"""
            SELECT ra.user_id AS "UserId",
                   ra.role_id AS "RoleId",
                   r.name     AS "RoleName"
              FROM role_assignment ra
              JOIN role r ON r.id = ra.role_id
             WHERE ra.company_id = {companyId}
               AND ra.project_id IS NULL
               AND r.scope = 'COMPANY'
               AND ra.user_id = ANY({users})
             UNION ALL
            SELECT tm.user_id AS "UserId",
                   ra.role_id AS "RoleId",
                   r.name     AS "RoleName"
              FROM role_assignment ra
              JOIN role r ON r.id = ra.role_id
              JOIN team_membership tm ON tm.team_id = ra.team_id
                                     AND tm.company_id = {companyId}
             WHERE ra.company_id = {companyId}
               AND ra.project_id IS NULL
               AND r.scope = 'COMPANY'
               AND tm.user_id = ANY({users})
            """).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The permissions <paramref name="userIds"/> hold through grants naming a project, direct and through their teams — the
    /// org chart's gaps (RoleAssignmentRepository.java:448, SQL kept).
    /// </summary>
    public static Task<List<HeldOnProject>> HeldOnProjectsAsync(
        this TcmsDbContext db, Guid companyId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        var users = userIds.ToArray();
        return db.Database.SqlQuery<HeldOnProject>($"""
            SELECT ra.user_id         AS "UserId",
                   ra.project_id      AS "ProjectId",
                   rp.permission_key  AS "PermissionKey"
              FROM role_assignment ra
              JOIN role_permission rp ON rp.role_id = ra.role_id
             WHERE ra.company_id = {companyId}
               AND ra.project_id IS NOT NULL
               AND ra.user_id = ANY({users})
             UNION
            SELECT tm.user_id         AS "UserId",
                   ra.project_id      AS "ProjectId",
                   rp.permission_key  AS "PermissionKey"
              FROM role_assignment ra
              JOIN role_permission rp ON rp.role_id = ra.role_id
              JOIN team_membership tm ON tm.team_id = ra.team_id
                                     AND tm.company_id = {companyId}
             WHERE ra.company_id = {companyId}
               AND ra.project_id IS NOT NULL
               AND tm.user_id = ANY({users})
            """).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// The permissions <paramref name="userIds"/> hold through company-wide grants, with the role's scope — the org chart's
    /// gaps (RoleAssignmentRepository.java:477, SQL kept).
    /// </summary>
    public static Task<List<HeldCompanyWide>> HeldCompanyWideAsync(
        this TcmsDbContext db, Guid companyId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        var users = userIds.ToArray();
        return db.Database.SqlQuery<HeldCompanyWide>($"""
            SELECT ra.user_id         AS "UserId",
                   r.scope            AS "RoleScope",
                   rp.permission_key  AS "PermissionKey"
              FROM role_assignment ra
              JOIN role r ON r.id = ra.role_id
              JOIN role_permission rp ON rp.role_id = ra.role_id
             WHERE ra.company_id = {companyId}
               AND ra.project_id IS NULL
               AND ra.user_id = ANY({users})
             UNION
            SELECT tm.user_id         AS "UserId",
                   r.scope            AS "RoleScope",
                   rp.permission_key  AS "PermissionKey"
              FROM role_assignment ra
              JOIN role r ON r.id = ra.role_id
              JOIN role_permission rp ON rp.role_id = ra.role_id
              JOIN team_membership tm ON tm.team_id = ra.team_id
                                     AND tm.company_id = {companyId}
             WHERE ra.company_id = {companyId}
               AND ra.project_id IS NULL
               AND tm.user_id = ANY({users})
            """).ToListAsync(cancellationToken);
    }
}
