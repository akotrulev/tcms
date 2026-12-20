using System.Diagnostics;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using PersistedRole = Tcms.Identity.Persistence.Role;
using WireRoleAssignment = Tcms.Http.Contract.RoleAssignment;

namespace Tcms.Identity;

/// <summary>
/// Inviting a person onto one project by email (plan 034): the company invitation's find-or-create, then Member on the
/// project, in one transaction. The caller has passed <c>project:members</c> on the project before this runs, and the answer
/// is the same whether or not the address already had an account.
/// </summary>
internal sealed class ProjectInviteService(
    TcmsDbContext db,
    MembershipInviteService memberships,
    RoleGrantService grants,
    AdminDirectory directory,
    ICompanyContext companyContext)
{
    public async Task<ProjectInvite> InviteAsync(
        Guid callerId, Guid projectId, ProjectInvitationInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        using var activity = IdentityTelemetry.Source.StartActivity(IdentityTelemetry.ProjectInviteSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyContext.CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, callerId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        var outcome = await InviteCheckedAsync(callerId, projectId, input, cancellationToken);
        var name = outcome switch
        {
            ProjectInvite.Invited => "invited",
            ProjectInvite.Unchanged => "unchanged",
            ProjectInvite.Invalid => "invalid",
            _ => throw new UnreachableException($"An invitation answered {outcome.GetType().Name}."),
        };
        activity?.SetTag(TelemetryAttributes.Outcome, name);
        IdentityTelemetry.ProjectInvitations.Add(1, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, name));
        return outcome;
    }

    private async Task<ProjectInvite> InviteCheckedAsync(
        Guid callerId, Guid projectId, ProjectInvitationInput input, CancellationToken cancellationToken)
    {
        if (MembershipInviteService.Validate(new UserInvitationInput(input.DisplayName, input.Email)) is { } errors)
        {
            return new ProjectInvite.Invalid(errors);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockProjectAsync(projectId, cancellationToken);
        var (membership, issued) = await memberships.FindOrInviteAsync(
            callerId, input.Email.Trim(), input.DisplayName.Trim(), cancellationToken);
        var grant = await grants.EnsureProjectGrantAsync(
            projectId, membership.UserId, PersistedRole.MemberId, callerId, "invitation", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var view = ViewOf(await directory.ViewOfAsync(grant, callerId, cancellationToken), membership);
        return issued.Issued ? new ProjectInvite.Invited(view) : new ProjectInvite.Unchanged(view);
    }

    /// <summary>The grant plus where the person's membership of this company stands — never their account's state elsewhere.</summary>
    internal static ProjectInvitation ViewOf(WireRoleAssignment grant, CompanyMembership membership)
    {
        ArgumentNullException.ThrowIfNull(grant);
        ArgumentNullException.ThrowIfNull(membership);
        return grant is { ProjectId: { } projectId, ProjectName: { } projectName, User: { } user }
            ? new ProjectInvitation(
                grant.GrantedAt,
                grant.GrantedBy,
                grant.Id,
                projectId,
                projectName,
                grant.Role,
                membership.Status == MembershipStatus.Invited ? ProjectInvitationStatus.INVITED : ProjectInvitationStatus.ACTIVE,
                grant.Team,
                user)
            : throw new InvalidOperationException($"Grant {grant.Id} is not a person's grant on a project the inviter sees.");
    }
}
