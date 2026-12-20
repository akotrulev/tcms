using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Identity.Persistence;
using Tcms.Project;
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
/// Granting, changing and revoking roles — the Java <c>RoleGrantService</c>. The gate depends on the scope of the grant:
/// <c>project:members</c> on the project for a PROJECT-scope grant, <c>company:members</c> for a company-wide one, decided
/// in one place (<see cref="AdminReach.MayStaff"/>). It runs before the payload is validated, so a refused caller learns
/// nothing about who is a member here.
/// </summary>
/// <remarks>
/// Plan 034: a person or team holds one direct grant per project, Manager is for one person on one project, and no write
/// here leaves a project without a Manager. Removing a person from the company is <see cref="MembershipRemovalService"/>'s
/// and may.
/// </remarks>
internal sealed partial class RoleGrantService(
    TcmsDbContext db,
    AdminDirectory directory,
    IPermissionEvaluator permissions,
    ICompanyContext companyContext,
    ITokenContext token,
    AfterCommit afterCommit,
    TimeProvider time,
    IIdGenerator ids,
    ILogger<RoleGrantService> logger) : IRoleGrantService, IProjectManagers
{
    private const string AuditGranted = "role_assignment.granted";
    private const string AuditChanged = "role_assignment.changed";
    private const string AuditRevoked = "role_assignment.revoked";
    private const string AuditTarget = "role_assignment";

    private static readonly string[] DuplicateGrantIndexes =
    [
        "uq_role_assignment_user", "uq_role_assignment_team", "uq_role_assignment_project_user", "uq_role_assignment_project_team",
    ];

    public async Task<RoleGrant> GrantAsync(Guid callerId, RoleAssignmentInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        using var activity = StartWrite(callerId, input.ProjectId);
        var outcome = await GrantGatedAsync(callerId, input, cancellationToken);
        Finish(activity, "grant", NameOf(outcome));
        return outcome;
    }

    /// <summary>Promotes or demotes a grant on a project, in place.</summary>
    public async Task<RoleChange> ChangeAsync(Guid callerId, Guid assignmentId, Guid roleId, CancellationToken cancellationToken)
    {
        using var activity = StartWrite(callerId, null);
        var outcome = await ChangeGatedAsync(callerId, assignmentId, roleId, activity, cancellationToken);
        Finish(activity, "change", NameOf(outcome));
        return outcome;
    }

    /// <summary>
    /// Revokes a grant. Absent and another company's are both <see cref="RoleRevocation.Revoked"/>; the membership baseline
    /// is never revocable here; a project's only Manager stays; a revoke that would leave the caller unable to revoke is
    /// rolled back, delete and audit both.
    /// </summary>
    public async Task<RoleRevocation> RevokeAsync(Guid callerId, Guid assignmentId, CancellationToken cancellationToken)
    {
        using var activity = StartWrite(callerId, null);
        var outcome = await RevokeGatedAsync(callerId, assignmentId, activity, cancellationToken);
        Finish(activity, "revoke", NameOf(outcome));
        return outcome;
    }

    public Task<bool> MayBeFirstManagerAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        return db.Set<CompanyMembership>().AnyAsync(
            row => row.CompanyId == companyId && row.UserId == userId && row.Status != MembershipStatus.Removed, cancellationToken);
    }

    public Task GrantFirstManagerAsync(Guid projectId, Guid userId, Guid grantedBy, CancellationToken cancellationToken) =>
        EnsureProjectGrantAsync(projectId, userId, PersistedRole.ManagerId, grantedBy, "first_manager", cancellationToken);

    /// <summary>
    /// The person's direct grant on the project: the one they hold, whatever its role, else a new one of
    /// <paramref name="roleId"/>. For a caller that has passed its own gate and holds the transaction.
    /// </summary>
    internal async Task<PersistedRoleAssignment> EnsureProjectGrantAsync(
        Guid projectId, Guid userId, Guid roleId, Guid grantedBy, string method, CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        var input = new RoleAssignmentInput(projectId, roleId, null, userId);
        if (await FindHeldAsync(companyId, input, cancellationToken) is { } held)
        {
            return held;
        }

        var now = time.GetUtcNow();
        var granted = PersistedRoleAssignment.ForUserOnProject(ids.NewId(), companyId, roleId, userId, projectId, grantedBy, now);
        db.Add(granted);
        db.Add(Audit(AuditGranted, granted, grantedBy, now));
        await db.SaveChangesAsync(cancellationToken);
        permissions.ForgetMemoizedAnswers();
        await afterCommit.RunAsync(
            db,
            _ =>
            {
                Count(method, "created");
                return Task.CompletedTask;
            },
            cancellationToken);
        return granted;
    }

    private async Task<RoleGrant> GrantGatedAsync(Guid callerId, RoleAssignmentInput input, CancellationToken cancellationToken)
    {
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

        if (await FindHeldAsync(companyId, input, cancellationToken) is { } held)
        {
            return await AlreadyHeldAsync(held, input, callerId, cancellationToken);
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
            var winner = await FindHeldAsync(companyId, input, cancellationToken)
                         ?? throw new InvalidOperationException("A duplicate grant lost its race, and no grant won it.", exception);
            return await AlreadyHeldAsync(winner, input, callerId, cancellationToken);
        }

        permissions.ForgetMemoizedAnswers();
        return new RoleGrant.Created(await directory.ViewOfAsync(granted, callerId, cancellationToken));
    }

    private async Task<RoleChange> ChangeGatedAsync(
        Guid callerId, Guid assignmentId, Guid roleId, Activity? activity, CancellationToken cancellationToken)
    {
        var grant = await GrantByIdAsync(assignmentId, cancellationToken);
        if (grant is null)
        {
            return new RoleChange.NotFound();
        }

        activity?.SetTag(TelemetryAttributes.ProjectId, grant.ProjectId);
        if (grant.RoleId == PersistedRole.CompanyMemberId)
        {
            return new RoleChange.Forbidden();
        }

        if (grant.ProjectId is { } projectId && !await ProjectExistsAsync(projectId, cancellationToken))
        {
            return new RoleChange.NotFound();
        }

        if (!(await directory.ReachOfAsync(callerId, cancellationToken)).MayStaff(grant.ProjectId))
        {
            return new RoleChange.Forbidden();
        }

        var assignableScope = await db.Set<PersistedRole>()
            .Where(role => role.Id == roleId && role.Assignable)
            .Select(role => role.Scope)
            .SingleOrDefaultAsync(cancellationToken);
        if (RoleGrantRules.ChangeError(roleId, assignableScope, grant) is { } error)
        {
            return new RoleChange.Invalid(
                new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["roleId"] = [error] });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await LockedGrantAsync(assignmentId, grant.ProjectId, cancellationToken) is not { } locked)
        {
            return new RoleChange.NotFound();
        }

        if (locked.RoleId != roleId)
        {
            if (await LeavesNoManagerAsync(locked, cancellationToken) is { } name)
            {
                return new RoleChange.LastManager(name);
            }

            var previous = locked.RoleId;
            locked.ChangeRole(roleId);
            db.Add(Audit(AuditChanged, locked, callerId, time.GetUtcNow(), previous));
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            permissions.ForgetMemoizedAnswers();
        }

        return new RoleChange.Changed(await directory.ViewOfAsync(locked, callerId, cancellationToken));
    }

    private async Task<RoleRevocation> RevokeGatedAsync(
        Guid callerId, Guid assignmentId, Activity? activity, CancellationToken cancellationToken)
    {
        var grant = await GrantByIdAsync(assignmentId, cancellationToken);
        if (grant is null)
        {
            return new RoleRevocation.Revoked();
        }

        activity?.SetTag(TelemetryAttributes.ProjectId, grant.ProjectId);
        if (grant.RoleId == PersistedRole.CompanyMemberId
            || !await db.Set<PersistedRole>().AnyAsync(role => role.Id == grant.RoleId, cancellationToken))
        {
            return new RoleRevocation.Forbidden();
        }

        if (grant.ProjectId is { } projectId && !await ProjectExistsAsync(projectId, cancellationToken))
        {
            return new RoleRevocation.NotFound();
        }

        if (!(await directory.ReachOfAsync(callerId, cancellationToken)).MayStaff(grant.ProjectId))
        {
            return new RoleRevocation.Forbidden();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await LockedGrantAsync(assignmentId, grant.ProjectId, cancellationToken) is not { } locked)
        {
            return new RoleRevocation.Revoked();
        }

        if (await LeavesNoManagerAsync(locked, cancellationToken) is { } name)
        {
            return new RoleRevocation.LastManager(name);
        }

        db.Add(Audit(AuditRevoked, locked, callerId, time.GetUtcNow()));
        db.Remove(locked);
        await db.SaveChangesAsync(cancellationToken);
        permissions.ForgetMemoizedAnswers();
        if (!await StillHoldsTheGateAsync(callerId, locked.ProjectId, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            permissions.ForgetMemoizedAnswers();
            return new RoleRevocation.SelfLockout();
        }

        await transaction.CommitAsync(cancellationToken);
        return new RoleRevocation.Revoked();
    }

    private Task<PersistedRoleAssignment?> GrantByIdAsync(Guid assignmentId, CancellationToken cancellationToken) =>
        db.Set<PersistedRoleAssignment>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == assignmentId, cancellationToken);

    /// <summary>The grant again, tracked, once its project is held: null when another write removed it meanwhile.</summary>
    private async Task<PersistedRoleAssignment?> LockedGrantAsync(
        Guid assignmentId, Guid? projectId, CancellationToken cancellationToken)
    {
        if (projectId is { } project)
        {
            await db.LockProjectAsync(project, cancellationToken);
        }

        return await db.Set<PersistedRoleAssignment>().SingleOrDefaultAsync(row => row.Id == assignmentId, cancellationToken);
    }

    /// <summary>
    /// The person's name when <paramref name="grant"/> is the only Manager grant its project has, else null. A person removed
    /// from the company keeps their row and counts for nothing, as the grant list shows none of theirs.
    /// </summary>
    private async Task<string?> LeavesNoManagerAsync(PersistedRoleAssignment grant, CancellationToken cancellationToken)
    {
        if (!grant.IsPersonsManagerGrant)
        {
            return null;
        }

        var companyId = CompanyId;
        var present = db.Set<CompanyMembership>()
            .Where(member => member.CompanyId == companyId && member.Status != MembershipStatus.Removed);
        var name = await present.Where(member => member.UserId == grant.UserId)
            .Select(member => member.DisplayName)
            .SingleOrDefaultAsync(cancellationToken);
        if (name is null)
        {
            return null;
        }

        var another = await db.Set<PersistedRoleAssignment>().AnyAsync(
            other => other.Id != grant.Id
                     && other.ProjectId == grant.ProjectId
                     && other.RoleId == PersistedRole.ManagerId
                     && present.Any(member => member.UserId == other.UserId),
            cancellationToken);
        return another ? null : name;
    }

    private async Task<RoleGrant> AlreadyHeldAsync(
        PersistedRoleAssignment held, RoleAssignmentInput input, Guid callerId, CancellationToken cancellationToken) =>
        held.RoleId == input.RoleId
            ? new RoleGrant.Existing(await directory.ViewOfAsync(held, callerId, cancellationToken))
            : new RoleGrant.AlreadyOnProject(await db.Set<PersistedRole>()
                .Where(role => role.Id == held.RoleId)
                .Select(role => role.Name)
                .SingleAsync(cancellationToken));

    /// <summary>
    /// Two writes of one grantee's grant at once: the loser meets one of the unique indexes and reads the winner's. Any other
    /// violation is not this and propagates.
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
            errors["roleId"] = [RoleGrantRules.ChooseARole];
        }
        else if (ScopeError(role.Scope, input.ProjectId) is { } scopeError)
        {
            errors["roleId"] = [scopeError];
        }
        else if (RoleGrantRules.ManagerError(role.Id, input.TeamId, input.ProjectId) is { } managerError)
        {
            errors["roleId"] = [managerError];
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

    /// <summary>
    /// What the grantee already holds where this grant would go: on a project their one direct grant of any role, company-wide
    /// the grant of the same role.
    /// </summary>
    private Task<PersistedRoleAssignment?> FindHeldAsync(Guid companyId, RoleAssignmentInput input, CancellationToken cancellationToken) =>
        db.Set<PersistedRoleAssignment>().AsNoTracking().SingleOrDefaultAsync(
            grant => grant.CompanyId == companyId
                     && grant.ProjectId == input.ProjectId
                     && (input.ProjectId != null || grant.RoleId == input.RoleId)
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

    private AuditEventEntity Audit(
        string action, PersistedRoleAssignment grant, Guid actorId, DateTimeOffset now, Guid? previousRoleId = null)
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
        if (previousRoleId is { } previous)
        {
            changes["previousRoleId"] = previous.ToString();
        }

        changes["scope"] = grant.IsCompanyScoped ? "COMPANY" : "PROJECT";
        if (grant.ProjectId is { } project)
        {
            changes["projectId"] = project.ToString();
        }

        return AuditEventEntity.Record(
            ids.NewId(), grant.CompanyId, grant.ProjectId, actorId, token.Token?.TokenId, action, AuditTarget, [grant.Id], changes.ToJsonString(), now);
    }

    private Activity? StartWrite(Guid callerId, Guid? projectId)
    {
        var activity = IdentityTelemetry.Source.StartActivity(IdentityTelemetry.RoleAssignmentWriteSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, callerId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        return activity;
    }

    private void Finish(Activity? activity, string method, string outcome)
    {
        activity?.SetTag(TelemetryAttributes.Method, method);
        activity?.SetTag(TelemetryAttributes.Outcome, outcome);
        Count(method, outcome);
    }

    private void Count(string method, string outcome)
    {
        IdentityTelemetry.RoleAssignmentWrites.Add(
            1,
            new KeyValuePair<string, object?>(TelemetryAttributes.Method, method),
            new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));
        Written(method, outcome);
    }

    private static string NameOf(RoleGrant outcome) => outcome switch
    {
        RoleGrant.Created => "created",
        RoleGrant.Existing => "existing",
        RoleGrant.AlreadyOnProject => "already_on_project",
        RoleGrant.Invalid => "invalid",
        RoleGrant.Forbidden => "forbidden",
        RoleGrant.NotFound => "not_found",
        _ => throw new UnreachableException($"A grant answered {outcome.GetType().Name}."),
    };

    private static string NameOf(RoleChange outcome) => outcome switch
    {
        RoleChange.Changed => "changed",
        RoleChange.Invalid => "invalid",
        RoleChange.Forbidden => "forbidden",
        RoleChange.NotFound => "not_found",
        RoleChange.LastManager => "last_manager",
        _ => throw new UnreachableException($"A change answered {outcome.GetType().Name}."),
    };

    private static string NameOf(RoleRevocation outcome) => outcome switch
    {
        RoleRevocation.Revoked => "revoked",
        RoleRevocation.Forbidden => "forbidden",
        RoleRevocation.NotFound => "not_found",
        RoleRevocation.SelfLockout => "self_lockout",
        RoleRevocation.LastManager => "last_manager",
        _ => throw new UnreachableException($"A revoke answered {outcome.GetType().Name}."),
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "Role grant write {Method} ended {Outcome}")]
    private partial void Written(string method, string outcome);
}
