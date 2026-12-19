using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using PersistedRoleAssignment = Tcms.Identity.Persistence.RoleAssignment;
using TeamEntity = Tcms.Identity.Persistence.Team;

namespace Tcms.Identity;

/// <summary>
/// Creating, editing, deleting and staffing a team — the Java <c>TeamWriteService</c>. The gate is <c>company:teams</c> at
/// COMPANY scope (<see cref="AdminReach.ManageTeams"/>), asked before the payload is judged, so a refused caller learns
/// nothing about the company's teams or people. Every change is audited; a write that changes nothing is not.
/// </summary>
internal sealed class TeamWriteService(
    TcmsDbContext db,
    AdminDirectory directory,
    IPermissionEvaluator permissions,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : ITeamWriteService
{
    private const string AuditTarget = "team";
    private const string AuditMemberTarget = "team_membership";

    public async Task<TeamWrite> CreateAsync(Guid callerId, TeamInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var reach = await directory.ReachOfAsync(callerId, cancellationToken);
        if (!reach.ManageTeams)
        {
            return new TeamWrite.Forbidden();
        }

        switch (TeamEdit.ValidateCreate(input, await TeamsAsync(cancellationToken)))
        {
            case TeamEdit.Outcome.Invalid invalid:
                return new TeamWrite.Invalid(invalid.Errors);
            case TeamEdit.Outcome.Valid { Edit: var edit }:
                var now = time.GetUtcNow();
                var team = TeamEntity.Create(ids.NewId(), CompanyId, edit.Name, edit.Description, edit.ParentTeamId, now);
                db.Add(team);
                db.Add(Audit(callerId, "team.created", AuditTarget, team.Id, TeamJson(team), now));
                await db.SaveChangesAsync(cancellationToken);
                return new TeamWrite.Created(await directory.TeamViewOfAsync(reach, team, cancellationToken));
            default:
                throw new InvalidOperationException("Unmapped team validation outcome.");
        }
    }

    public async Task<TeamWrite> UpdateAsync(Guid callerId, Guid teamId, TeamInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var reach = await directory.ReachOfAsync(callerId, cancellationToken);
        if (!reach.ManageTeams)
        {
            return new TeamWrite.Forbidden();
        }

        if (await FindAsync(teamId, cancellationToken) is not { } team)
        {
            return new TeamWrite.NotFound();
        }

        switch (TeamEdit.ValidateEdit(input, team, await TeamsAsync(cancellationToken)))
        {
            case TeamEdit.Outcome.Invalid invalid:
                return new TeamWrite.Invalid(invalid.Errors);
            case TeamEdit.Outcome.Valid { Edit: var edit }:
                var now = time.GetUtcNow();
                team.ApplyEdit(edit.Name, edit.Description, edit.ParentTeamId, now);
                db.Add(Audit(callerId, "team.updated", AuditTarget, team.Id, TeamJson(team), now));
                await db.SaveChangesAsync(cancellationToken);
                return new TeamWrite.Updated(await directory.TeamViewOfAsync(reach, team, cancellationToken));
            default:
                throw new InvalidOperationException("Unmapped team validation outcome.");
        }
    }

    /// <summary>
    /// Deletes a team nothing points at. Memberships go with it (they confer nothing); a grant through the team or a child
    /// team refuses with the counts, because the cascade would revoke the grant silently.
    /// </summary>
    public async Task<TeamWrite> DeleteAsync(Guid callerId, Guid teamId, CancellationToken cancellationToken)
    {
        if (!(await directory.ReachOfAsync(callerId, cancellationToken)).ManageTeams)
        {
            return new TeamWrite.Forbidden();
        }

        if (await FindAsync(teamId, cancellationToken) is not { } team)
        {
            return new TeamWrite.NotFound();
        }

        var grants = await db.Set<PersistedRoleAssignment>().CountAsync(grant => grant.TeamId == teamId, cancellationToken);
        var children = await db.Set<TeamEntity>().CountAsync(child => child.ParentTeamId == teamId, cancellationToken);
        if (grants > 0 || children > 0)
        {
            return new TeamWrite.StillInUse(grants, children);
        }

        db.Add(Audit(callerId, "team.deleted", AuditTarget, teamId, TeamJson(team), time.GetUtcNow()));
        db.Remove(team);
        await db.SaveChangesAsync(cancellationToken);
        permissions.ForgetMemoizedAnswers();
        return new TeamWrite.Deleted();
    }

    /// <summary>
    /// Staffs or re-flags one person. They must be an ACTIVE or INVITED member of this company — a sibling company's
    /// account or a REMOVED member is <see cref="TeamWrite.NotFound"/> and no row is written. A promotion keeps
    /// <c>joined_at</c>; a repeat that changes nothing writes nothing.
    /// </summary>
    /// <param name="lead">Null when the body carried no flag: <c>{}</c> must not read as <c>lead: false</c> and demote.</param>
    public async Task<TeamWrite> PutMemberAsync(Guid callerId, Guid teamId, Guid userId, bool? lead, CancellationToken cancellationToken)
    {
        var reach = await directory.ReachOfAsync(callerId, cancellationToken);
        if (!reach.ManageTeams)
        {
            return new TeamWrite.Forbidden();
        }

        if (lead is not { } leads)
        {
            return new TeamWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>
            {
                ["lead"] = ["Say whether this person leads the team."],
            });
        }

        if (await FindAsync(teamId, cancellationToken) is not { } team || !await IsStaffableAsync(userId, cancellationToken))
        {
            return new TeamWrite.NotFound();
        }

        var now = time.GetUtcNow();
        var existing = await db.Set<TeamMembership>()
            .SingleOrDefaultAsync(membership => membership.TeamId == teamId && membership.UserId == userId, cancellationToken);
        if (existing is not null && existing.IsLead == leads)
        {
            return new TeamWrite.Updated(await directory.TeamViewOfAsync(reach, team, cancellationToken));
        }

        if (existing is null)
        {
            db.Add(TeamMembership.Join(CompanyId, teamId, userId, leads, now));
        }
        else
        {
            existing.SetLead(leads);
        }

        var changes = new JsonObject { ["teamId"] = teamId.ToString(), ["userId"] = userId.ToString(), ["lead"] = leads };
        db.Add(Audit(callerId, "team_membership.put", AuditMemberTarget, teamId, changes.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        permissions.ForgetMemoizedAnswers();
        return new TeamWrite.Updated(await directory.TeamViewOfAsync(reach, team, cancellationToken));
    }

    /// <summary>Takes one person off a team; somebody not on it is <see cref="TeamWrite.Deleted"/> too, and nothing is audited.</summary>
    public async Task<TeamWrite> RemoveMemberAsync(Guid callerId, Guid teamId, Guid userId, CancellationToken cancellationToken)
    {
        if (!(await directory.ReachOfAsync(callerId, cancellationToken)).ManageTeams)
        {
            return new TeamWrite.Forbidden();
        }

        if (await FindAsync(teamId, cancellationToken) is null)
        {
            return new TeamWrite.NotFound();
        }

        var existing = await db.Set<TeamMembership>()
            .SingleOrDefaultAsync(membership => membership.TeamId == teamId && membership.UserId == userId, cancellationToken);
        if (existing is null)
        {
            return new TeamWrite.Deleted();
        }

        var changes = new JsonObject { ["teamId"] = teamId.ToString(), ["userId"] = userId.ToString() };
        db.Remove(existing);
        db.Add(Audit(callerId, "team_membership.removed", AuditMemberTarget, teamId, changes.ToJsonString(), time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
        permissions.ForgetMemoizedAnswers();
        return new TeamWrite.Deleted();
    }

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private Task<TeamEntity?> FindAsync(Guid teamId, CancellationToken cancellationToken) =>
        db.Set<TeamEntity>().SingleOrDefaultAsync(team => team.Id == teamId, cancellationToken);

    private async Task<IReadOnlyList<TeamEntity>> TeamsAsync(CancellationToken cancellationToken) =>
        await db.Set<TeamEntity>().AsNoTracking().OrderBy(team => team.Name).ToListAsync(cancellationToken);

    private Task<bool> IsStaffableAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        return db.Set<CompanyMembership>().AnyAsync(
            membership => membership.CompanyId == companyId
                          && membership.UserId == userId
                          && (membership.Status == MembershipStatus.Active || membership.Status == MembershipStatus.Invited),
            cancellationToken);
    }

    private AuditEventEntity Audit(Guid actorId, string action, string target, Guid targetId, string changes, DateTimeOffset now) =>
        AuditEventEntity.Record(ids.NewId(), CompanyId, null, actorId, token.Token?.TokenId, action, target, [targetId], changes, now);

    private static string TeamJson(TeamEntity team) =>
        new JsonObject { ["name"] = team.Name, ["parentTeamId"] = team.ParentTeamId?.ToString() }.ToJsonString();
}
