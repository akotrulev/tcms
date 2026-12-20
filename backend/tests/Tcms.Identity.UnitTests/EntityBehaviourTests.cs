using Tcms.Identity.Persistence;

namespace Tcms.Identity.UnitTests;

/// <summary>
/// The behaviour partials of <c>AppUser</c>, <c>CompanyMembership</c>, <c>RoleAssignment</c> and
/// <c>InstanceRoleAssignment</c> — the Java entities' factories and transitions.
/// </summary>
[TestFixture]
public sealed class EntityBehaviourTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 30, 0, TimeSpan.FromHours(2));
    private static readonly DateTimeOffset Later = Now.AddHours(1);
    private static readonly Guid Company = new("0000b200-0000-0000-0000-0000000000c1");
    private static readonly Guid User = new("0000b200-0000-0000-0000-0000000000a1");
    private static readonly Guid Team = new("0000b200-0000-0000-0000-0000000000e1");
    private static readonly Guid ProjectId = new("0000b200-0000-0000-0000-0000000000f1");
    private static readonly Guid Grant = new("0000b200-0000-0000-0000-0000000000d1");

    [Test]
    public void Should_StartInvitedWithDefaults_When_AnAccountIsInvited()
    {
        var user = AppUser.Invite(User, "Mixed.Case@Example.Test", "M. Case", Now);

        Assert.Multiple(() =>
        {
            Assert.That(user.Status, Is.EqualTo(UserStatus.Invited));
            Assert.That(user.IsActive, Is.False);
            Assert.That(user.Email, Is.EqualTo("Mixed.Case@Example.Test"), "stored as typed");
            Assert.That(user.Locale, Is.EqualTo("en"));
            Assert.That(user.Timezone, Is.EqualTo("UTC"));
            Assert.That(user.PasswordHash, Is.Null);
            Assert.That(user.CreatedAt, Is.EqualTo(new DateTime(2026, 12, 17, 7, 30, 0, DateTimeKind.Utc)));
            Assert.That(user.CreatedAt.Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }

    [Test]
    public void Should_BeActiveAtOnce_When_AnAccountIsFederated()
    {
        var user = AppUser.Federate(User, "sso@example.test", "S. So", Now);

        Assert.Multiple(() =>
        {
            Assert.That(user.IsActive, Is.True);
            Assert.That(user.PasswordHash, Is.Null);
        });
    }

    [Test]
    public void Should_RevokeEarlierSessions_When_AnAccountIsActivated()
    {
        var user = AppUser.Invite(User, "a@example.test", "A", Now);

        user.Activate("$2a$hash", Later);

        Assert.Multiple(() =>
        {
            Assert.That(user.IsActive, Is.True);
            Assert.That(user.PasswordHash, Is.EqualTo("$2a$hash"));
            Assert.That(user.PermissionVersion, Is.EqualTo(1));
            Assert.That(user.UpdatedAt, Is.EqualTo(Later.UtcDateTime));
        });
    }

    [Test]
    public void Should_RevokeEarlierSessions_When_AnAccountIsDeactivated()
    {
        var user = AppUser.Federate(User, "a@example.test", "A", Now);

        user.Deactivate(Later);

        Assert.Multiple(() =>
        {
            Assert.That(user.Status, Is.EqualTo(UserStatus.Deactivated));
            Assert.That(user.PermissionVersion, Is.EqualTo(1));
            Assert.That(user.LockVersion, Is.EqualTo(2), "one bump for the change, one for the revocation");
        });
    }

    [Test]
    public void Should_KeepSessions_When_ThePasswordChangesOrALoginIsRecorded()
    {
        var user = AppUser.Federate(User, "a@example.test", "A", Now);

        user.ChangePassword("$2a$other", Later);
        user.RecordLogin(Later);

        Assert.Multiple(() =>
        {
            Assert.That(user.PasswordHash, Is.EqualTo("$2a$other"));
            Assert.That(user.LastLoginAt, Is.EqualTo(Later.UtcDateTime));
            Assert.That(user.PermissionVersion, Is.Zero);
            Assert.That(user.LockVersion, Is.EqualTo(2));
        });
    }

    [Test]
    public void Should_WalkTheMembershipLifecycle_When_InvitedAcceptedRenamedAndRemoved()
    {
        var membership = CompanyMembership.Invite(Company, User, "A. Member", null, Now);
        var invited = (membership.Status, membership.IsActive, membership.InvitedAt);

        membership.Accept(Later);
        var accepted = (membership.Status, membership.IsActive, membership.AcceptedAt);
        membership.Rename("A. Renamed");
        membership.Remove();

        Assert.Multiple(() =>
        {
            Assert.That(invited, Is.EqualTo((MembershipStatus.Invited, false, Now.UtcDateTime)));
            Assert.That(accepted, Is.EqualTo((MembershipStatus.Active, true, (DateTime?)Later.UtcDateTime)));
            Assert.That(membership.DisplayName, Is.EqualTo("A. Renamed"));
            Assert.That(membership.Status, Is.EqualTo(MembershipStatus.Removed));
            Assert.That(membership.LockVersion, Is.EqualTo(3));
        });
    }

    [Test]
    public void Should_ForgetTheAcceptance_When_AMembershipIsReinvited()
    {
        var membership = CompanyMembership.Invite(Company, User, "A. Member", null, Now);
        membership.Accept(Now);

        membership.Reinvite("A. Again", Grant, Later);

        Assert.Multiple(() =>
        {
            Assert.That(membership.Status, Is.EqualTo(MembershipStatus.Invited));
            Assert.That(membership.AcceptedAt, Is.Null);
            Assert.That(membership.InvitedBy, Is.EqualTo(Grant));
            Assert.That(membership.InvitedAt, Is.EqualTo(Later.UtcDateTime));
            Assert.That(membership.DisplayName, Is.EqualTo("A. Again"));
        });
    }

    [Test]
    public void Should_NameOneSubjectAndTheProject_When_AUserIsGrantedOnAProject()
    {
        var grant = RoleAssignment.ForUserOnProject(Grant, Company, Role.ManagerId, User, ProjectId, null, Now);

        Assert.Multiple(() =>
        {
            Assert.That(grant.UserId, Is.EqualTo(User));
            Assert.That(grant.TeamId, Is.Null);
            Assert.That(grant.ProjectId, Is.EqualTo(ProjectId));
            Assert.That(grant.IsCompanyScoped, Is.False);
            Assert.That(grant.GrantedAt, Is.EqualTo(Now.UtcDateTime));
        });
    }

    [Test]
    public void Should_CoverTheCompany_When_ATeamIsGrantedCompanyWide()
    {
        var grant = RoleAssignment.ForTeamOnCompany(Grant, Company, Role.CompanyAdminId, Team, User, Now);

        Assert.Multiple(() =>
        {
            Assert.That(grant.TeamId, Is.EqualTo(Team));
            Assert.That(grant.UserId, Is.Null);
            Assert.That(grant.IsCompanyScoped, Is.True);
            Assert.That(grant.GrantedBy, Is.EqualTo(User));
        });
    }

    [Test]
    public void Should_NameTheTeam_When_ATeamIsGrantedOnAProject()
    {
        var grant = RoleAssignment.ForTeamOnProject(Grant, Company, Role.MemberId, Team, ProjectId, null, Now);

        Assert.That((grant.TeamId, grant.ProjectId), Is.EqualTo(((Guid?)Team, (Guid?)ProjectId)));
    }

    [Test]
    public void Should_CoverTheCompany_When_AUserIsGrantedCompanyWide()
    {
        var grant = RoleAssignment.ForUserOnCompany(Grant, Company, Role.CompanyMemberId, User, null, Now);

        Assert.That(grant.IsCompanyScoped, Is.True);
    }

    [Test]
    public void Should_RefuseTheGrant_When_AProjectGrantHasNoProject()
    {
        Assert.That(() => RoleAssignment.ForUserOnProject(Grant, Company, Role.MemberId /* 034: was Viewer. Any project role does: the refusal is the empty project id. */, User, Guid.Empty, null, Now),
            Throws.ArgumentException.With.Message.Contains("ForUserOnCompany"));
    }

    [Test]
    public void Should_ChangeOnlyTheRole_When_AGrantIsPromoted()
    {
        var grant = RoleAssignment.ForUserOnProject(Grant, Company, Role.MemberId, User, ProjectId, null, Now);

        grant.ChangeRole(Role.ManagerId);

        Assert.Multiple(() =>
        {
            Assert.That(grant.RoleId, Is.EqualTo(Role.ManagerId));
            Assert.That(grant.UserId, Is.EqualTo(User));
            Assert.That(grant.ProjectId, Is.EqualTo(ProjectId));
        });
    }

    [Test]
    public void Should_CountAsAProjectsManager_When_APersonHoldsManagerOnIt()
    {
        var grant = RoleAssignment.ForUserOnProject(Grant, Company, Role.ManagerId, User, ProjectId, null, Now);

        Assert.That(grant.IsPersonsManagerGrant, Is.True);
    }

    [Test]
    public void Should_NotCountAsAProjectsManager_When_TheManagerRowIsATeams()
    {
        var grant = RoleAssignment.ForTeamOnProject(Grant, Company, Role.ManagerId, Team, ProjectId, null, Now);

        Assert.That(grant.IsPersonsManagerGrant, Is.False);
    }

    [Test]
    public void Should_NotCountAsAProjectsManager_When_TheManagerRowIsCompanyWide()
    {
        var grant = RoleAssignment.ForUserOnCompany(Grant, Company, Role.ManagerId, User, null, Now);

        Assert.That(grant.IsPersonsManagerGrant, Is.False);
    }

    [Test]
    public void Should_NotCountAsAProjectsManager_When_ThePersonIsAMember()
    {
        var grant = RoleAssignment.ForUserOnProject(Grant, Company, Role.MemberId, User, ProjectId, null, Now);

        Assert.That(grant.IsPersonsManagerGrant, Is.False);
    }

    [Test]
    public void Should_GrantAPersonAtSystemScope_When_AnInstanceRoleIsAssigned()
    {
        var grant = InstanceRoleAssignment.ForUser(Grant, Role.InstanceAdminId, User, null, Now);

        Assert.Multiple(() =>
        {
            Assert.That(grant.RoleId, Is.EqualTo(Role.InstanceAdminId));
            Assert.That(grant.UserId, Is.EqualTo(User));
            Assert.That(grant.GrantedAt, Is.EqualTo(Now.UtcDateTime));
        });
    }
}
