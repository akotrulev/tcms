using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using PersistedRole = Tcms.Identity.Persistence.Role;
using PersistedRoleScope = Tcms.Identity.Persistence.RoleScope;
using PersistedRoleAssignment = Tcms.Identity.Persistence.RoleAssignment;
using ProjectEntity = Tcms.Project.Persistence.Project;
using TeamEntity = Tcms.Identity.Persistence.Team;

using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;

namespace Tcms.Identity;

/// <summary>
/// Granting and revoking roles — the Java <c>RoleGrantService</c>. The gate depends on the scope of the grant:
/// <c>project:members</c> on the project for a PROJECT-scope grant, <c>company:members</c> for a company-wide one, decided
/// in one place (<see cref="AdminReach.MayStaff"/>). It runs before the payload is validated, so a refused caller learns
/// nothing about who is a member here.
/// </summary>
internal sealed class RoleGrantService(
    TcmsDbContext db,
    AdminDirectory directory,
    IPermissionEvaluator permissions,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : IRoleGrantService
{
    private const string AuditGranted = "role_assignment.granted";
    private const string AuditRevoked = "role_assignment.revoked";
    private const string AuditTarget = "role_assignment";
    private static readonly string[] DuplicateGrantIndexes = ["uq_role_assignment_user", "uq_role_assignment_team"];

    public async Task<RoleGrant> GrantAsync(Guid callerId, RoleAssignmentInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var companyId = CompanyId;
        if (input.ProjectId is { } projectId && !await ProjectExistsAsync(projectId, cancellationToken))
        {
            return new RoleGrant.NotFound();
        }

        if (!(await directory.ReachOfAsync(callerId, cancellationToken)).MayStaff(input.ProjectId))
        {
            return new RoleGrant.Forbidden();
        }

        if (await ValidateAsync(companyId, input, cancellationToken) is { } errors)
        {
            return new RoleGrant.Invalid(errors);
        }

        if (await FindIdenticalAsync(companyId, input, cancellationToken) is { } existing)
        {
            return new RoleGrant.Existing(await directory.ViewOfAsync(existing, callerId, cancellationToken));
        }

        var now = time.GetUtcNow();
        var granted = Assignment(ids.NewId(), companyId, input, callerId, now);
        db.Add(granted);
        db.Add(Audit(AuditGranted, granted, callerId, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsDuplicateGrant(exception))
        {
            db.ChangeTracker.Clear();
            var winner = await FindIdenticalAsync(companyId, input, cancellationToken)
                         ?? throw new InvalidOperationException("A duplicate grant lost its race, and no grant won it.", exception);
            return new RoleGrant.Existing(await directory.ViewOfAsync(winner, callerId, cancellationToken));
        }

        permissions.ForgetMemoizedAnswers();
        return new RoleGrant.Created(await directory.ViewOfAsync(granted, callerId, cancellationToken));
    }

    /// <summary>
    /// Revokes a grant. Absent and another company's are both <see cref="RoleRevocation.Revoked"/>; the membership baseline
    /// is never revocable here; a revoke that would leave the caller unable to revoke is rolled back, delete and audit both.
    /// </summary>
    public async Task<RoleRevocation> RevokeAsync(Guid callerId, Guid assignmentId, CancellationToken cancellationToken)
    {
        var grant = await db.Set<PersistedRoleAssignment>().SingleOrDefaultAsync(row => row.Id == assignmentId, cancellationToken);
        if (grant is null)
        {
            return RoleRevocation.Revoked;
        }

        if (grant.RoleId == PersistedRole.CompanyMemberId
            || !await db.Set<PersistedRole>().AnyAsync(role => role.Id == grant.RoleId, cancellationToken))
        {
            return RoleRevocation.Forbidden;
        }

        if (grant.ProjectId is { } projectId && !await ProjectExistsAsync(projectId, cancellationToken))
        {
            return RoleRevocation.NotFound;
        }

        if (!(await directory.ReachOfAsync(callerId, cancellationToken)).MayStaff(grant.ProjectId))
        {
            return RoleRevocation.Forbidden;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Add(Audit(AuditRevoked, grant, callerId, time.GetUtcNow()));
        db.Remove(grant);
        await db.SaveChangesAsync(cancellationToken);
        permissions.ForgetMemoizedAnswers();
        if (!await StillHoldsTheGateAsync(callerId, grant.ProjectId, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            permissions.ForgetMemoizedAnswers();
            return RoleRevocation.SelfLockout;
        }

        await transaction.CommitAsync(cancellationToken);
        return RoleRevocation.Revoked;
    }

    /// <summary>
    /// Two admins granting the same role at once: the loser meets <c>uq_role_assignment_user</c>/<c>_team</c>, its intent is
    /// satisfied, and it answers the winner's grant. Any other violation is not this and propagates.
    /// </summary>
    private static bool IsDuplicateGrant(DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } unique
        && DuplicateGrantIndexes.Contains(unique.ConstraintName);

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private Task<bool> ProjectExistsAsync(Guid projectId, CancellationToken cancellationToken) =>
        db.Set<ProjectEntity>().AnyAsync(project => project.Id == projectId, cancellationToken);

    private async Task<bool> StillHoldsTheGateAsync(Guid callerId, Guid? projectId, CancellationToken cancellationToken) =>
        projectId is { } project
            ? (await permissions.EvaluateAsync(callerId, project, cancellationToken)).Has(AdminDirectory.ManageProjectMembers)
            : (await permissions.EvaluateCompanyWideAsync(callerId, cancellationToken)).Has(AdminDirectory.ManageCompanyMembers);

    /// <summary>Everything wrong with the payload at once, or null.</summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>?> ValidateAsync(
        Guid companyId, RoleAssignmentInput input, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var hasUser = input.UserId is not null;
        var hasTeam = input.TeamId is not null;
        if (hasUser == hasTeam)
        {
            errors["userId"] = [hasUser
                ? "Grant the role to a person or to a team, not to both."
                : "Choose a person or a team to grant the role to."];
        }

        var role = await db.Set<PersistedRole>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == input.RoleId, cancellationToken);
        if (role is null || !role.Assignable)
        {
            errors["roleId"] = ["Choose a role."];
        }
        else if (ScopeError(role.Scope, input.ProjectId) is { } scopeError)
        {
            errors["roleId"] = [scopeError];
        }

        if (hasUser && !hasTeam && input.UserId is { } userId
            && !await db.Set<CompanyMembership>().AnyAsync(row => row.CompanyId == companyId && row.UserId == userId, cancellationToken))
        {
            errors["userId"] = ["That person is not a member of this company."];
        }

        if (hasTeam && !hasUser && input.TeamId is { } teamId
            && !await db.Set<TeamEntity>().AnyAsync(team => team.Id == teamId, cancellationToken))
        {
            errors["teamId"] = ["That team does not exist in this company."];
        }

        return errors.Count == 0 ? null : errors;
    }

    /// <summary>
    /// A SYSTEM role lives in <c>instance_role_assignment</c> and is the operator's to grant; a COMPANY role cannot be pinned
    /// to one project; a PROJECT role held company-wide is inherited, which is allowed.
    /// </summary>
    internal static string? ScopeError(string roleScope, Guid? projectId) => roleScope switch
    {
        PersistedRoleScope.System => "Instance-wide roles are granted by the operator, not from here.",
        PersistedRoleScope.Company when projectId is not null =>
            "This role applies to the whole company, so it cannot be granted on a single project.",
        _ => null,
    };

    private Task<PersistedRoleAssignment?> FindIdenticalAsync(Guid companyId, RoleAssignmentInput input, CancellationToken cancellationToken) =>
        db.Set<PersistedRoleAssignment>().AsNoTracking().SingleOrDefaultAsync(
            grant => grant.CompanyId == companyId
                     && grant.RoleId == input.RoleId
                     && grant.ProjectId == input.ProjectId
                     && (input.UserId != null ? grant.UserId == input.UserId : grant.TeamId == input.TeamId),
            cancellationToken);

    private static PersistedRoleAssignment Assignment(
        Guid id, Guid companyId, RoleAssignmentInput input, Guid callerId, DateTimeOffset now) =>
        (input.UserId, input.TeamId, input.ProjectId) switch
        {
            ({ } user, _, null) => PersistedRoleAssignment.ForUserOnCompany(id, companyId, input.RoleId, user, callerId, now),
            ({ } user, _, { } project) => PersistedRoleAssignment.ForUserOnProject(id, companyId, input.RoleId, user, project, callerId, now),
            (null, { } team, null) => PersistedRoleAssignment.ForTeamOnCompany(id, companyId, input.RoleId, team, callerId, now),
            (null, { } team, { } project) => PersistedRoleAssignment.ForTeamOnProject(id, companyId, input.RoleId, team, project, callerId, now),
            _ => throw new InvalidOperationException("A validated grant names exactly one subject."),
        };

    private AuditEventEntity Audit(string action, PersistedRoleAssignment grant, Guid actorId, DateTimeOffset now)
    {
        var changes = new JsonObject();
        if (grant.UserId is { } user)
        {
            changes["userId"] = user.ToString();
        }
        else
        {
            changes["teamId"] = grant.TeamId?.ToString();
        }

        changes["roleId"] = grant.RoleId.ToString();
        changes["scope"] = grant.IsCompanyScoped ? "COMPANY" : "PROJECT";
        if (grant.ProjectId is { } project)
        {
            changes["projectId"] = project.ToString();
        }

        return AuditEventEntity.Record(
            ids.NewId(), grant.CompanyId, grant.ProjectId, actorId, token.Token?.TokenId, action, AuditTarget, [grant.Id], changes.ToJsonString(), now);
    }
}
