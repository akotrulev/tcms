using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Identity;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Provisioning;

/// <summary>
/// Brings a client company into existence: the company row, its vocabularies and display-key counters, an optional first
/// project, the first Company Admin as an invitation, and the operator audit entry — the Java
/// <c>CompanyProvisioningService</c>, and the only provisioning path.
/// </summary>
/// <remarks>
/// <para>Runs in the scope of the company it provisions, whose id is decided before the scope opens: the seed functions
/// and every policy check <c>app.current_company</c>.</para>
/// <para>Every step is "create if absent", so a re-run tops a company up, and nothing that exists is updated: a differing
/// name on a re-run is left alone. Two runs racing for one slug are settled by <c>uq_company_slug</c>; the loser fails.</para>
/// <para>No actor is recorded: a CLI run has nobody to attribute, and an invented one would read as a real operator.</para>
/// </remarks>
internal sealed partial class CompanyProvisioningService(
    TcmsDbContext db,
    ICompanyContext companyContext,
    IAppUserRepository users,
    IInvitationService invitations,
    TimeProvider time,
    IIdGenerator ids,
    ILogger<CompanyProvisioningService> logger)
{
    private const string AuditAction = "company.provision";
    private const string AuditTarget = "company";

    public async Task<ProvisionCompanyResult> ProvisionAsync(ProvisionCompanyRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        Activity.Current?.SetTag(TelemetryAttributes.CompanyId, companyId);
        var now = time.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var companyCreated = await CreateCompanyIfAbsentAsync(companyId, request, now, cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT tcms_seed_company_defaults({companyId})", cancellationToken);
        var (admin, adminCreated) = await FindOrInviteAdminAsync(request, now, cancellationToken);
        var membershipCreated = await InviteMembershipIfAbsentAsync(companyId, admin.Id, request.AdminName, now, cancellationToken);
        var grantCreated = await GrantCompanyAdminIfAbsentAsync(companyId, admin.Id, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        var baselineGrants = await GrantCompanyReadBaselineAsync(companyId, cancellationToken);
        var (projectId, projectCreated) = await CreateFirstProjectIfAskedAsync(companyId, request.FirstProject, now, cancellationToken);
        var invitation = await invitations.IssueIfPendingAsync(companyId, admin.Id, null, cancellationToken);

        var result = new ProvisionCompanyResult(
            companyId,
            companyCreated,
            admin.Id,
            adminCreated,
            membershipCreated,
            grantCreated,
            baselineGrants,
            projectId,
            projectCreated,
            invitation.AcceptUrl,
            invitation.ExpiresAt);
        db.Add(InstanceAuditEvent.Record(
            ids.NewId(), null, AuditAction, companyId, AuditTarget, ChangesOf(request, result).ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        Provisioned(companyId, companyCreated, admin.Id, projectId, result.WasNoOp);
        return result;
    }

    /// <summary>The address, because it is what the operator typed; whether a link was minted, and never the link.</summary>
    internal static JsonObject ChangesOf(ProvisionCompanyRequest request, ProvisionCompanyResult result)
    {
        var changes = new JsonObject
        {
            ["slug"] = request.Slug,
            ["displayName"] = request.DisplayName,
            ["companyCreated"] = result.CompanyCreated,
            ["adminEmail"] = request.AdminEmail,
            ["adminUserId"] = result.AdminUserId.ToString(),
            ["adminUserCreated"] = result.AdminUserCreated,
            ["membershipCreated"] = result.MembershipCreated,
            ["adminGrantCreated"] = result.AdminGrantCreated,
            ["baselineGrantsCreated"] = result.BaselineGrantsCreated,
            ["projectCreated"] = result.ProjectCreated,
            ["invitationIssued"] = result.InvitationLink is not null,
            ["noOp"] = result.WasNoOp,
        };
        if (result.ProjectId is { } projectId)
        {
            changes["projectId"] = projectId.ToString();
        }

        return changes;
    }

    /// <summary>Saved at once: the seed function and every later row refer to the company.</summary>
    private async Task<bool> CreateCompanyIfAbsentAsync(
        Guid companyId, ProvisionCompanyRequest request, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await db.Set<Company>().AnyAsync(company => company.Id == companyId, cancellationToken))
        {
            return false;
        }

        db.Add(Company.Provision(companyId, request.Slug, request.DisplayName, now));
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<(AppUser Admin, bool Created)> FindOrInviteAdminAsync(
        ProvisionCompanyRequest request, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await users.FindByEmailAsync(request.AdminEmail, cancellationToken) is { } existing)
        {
            return (existing, false);
        }

        var invited = AppUser.Invite(ids.NewId(), request.AdminEmail, request.AdminName, now);
        db.Add(invited);
        return (invited, true);
    }

    /// <summary>INVITED, never ACTIVE: accepting is the person's own act, which an operator must not be able to fabricate.</summary>
    private async Task<bool> InviteMembershipIfAbsentAsync(
        Guid companyId, Guid userId, string displayName, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await db.Set<CompanyMembership>().AnyAsync(row => row.CompanyId == companyId && row.UserId == userId, cancellationToken))
        {
            return false;
        }

        db.Add(CompanyMembership.Invite(companyId, userId, displayName, null, now));
        return true;
    }

    /// <summary>Company-wide: a grant per project would exclude every project the client creates afterwards.</summary>
    private async Task<bool> GrantCompanyAdminIfAbsentAsync(
        Guid companyId, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var held = await db.Set<RoleAssignment>().AnyAsync(
            grant => grant.CompanyId == companyId
                && grant.RoleId == Role.CompanyAdminId
                && grant.UserId == userId
                && grant.ProjectId == null,
            cancellationToken);
        if (held)
        {
            return false;
        }

        db.Add(RoleAssignment.ForUserOnCompany(ids.NewId(), companyId, Role.CompanyAdminId, userId, null, now));
        return true;
    }

    /// <summary>Every member who lacks it, not only the new administrator: re-running is how an older company is repaired.</summary>
    private async Task<int> GrantCompanyReadBaselineAsync(Guid companyId, CancellationToken cancellationToken) =>
        (await db.Database
            .SqlQuery<int>($"SELECT tcms_grant_company_read_baseline({companyId}) AS \"Value\"")
            .ToListAsync(cancellationToken))
        .Single();

    /// <summary>An existing project is seeded again too: the function adds only what a later release introduced.</summary>
    private async Task<(Guid? ProjectId, bool Created)> CreateFirstProjectIfAskedAsync(
        Guid companyId, FirstProjectRequest? asked, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (asked is null)
        {
            return (null, false);
        }

        var existing = await db.Set<ProjectEntity>().SingleOrDefaultAsync(project => project.Key == asked.Key, cancellationToken);
        var project = existing ?? ProjectEntity.Create(ids.NewId(), companyId, asked.Key, asked.Name, null, now);
        if (existing is null)
        {
            db.Add(project);
            await db.SaveChangesAsync(cancellationToken);
        }

        await db.Database.ExecuteSqlAsync($"SELECT tcms_seed_project_defaults({companyId}, {project.Id})", cancellationToken);
        return (project.Id, existing is null);
    }

    [LoggerMessage(Level = LogLevel.Information, Message =
        "Provisioned company {CompanyId} (created: {Created}) with administrator {AdminUserId} and first project {ProjectId}; no-op: {NoOp}")]
    private partial void Provisioned(Guid companyId, bool created, Guid adminUserId, Guid? projectId, bool noOp);
}
