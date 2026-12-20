using Tcms.Identity.Persistence;

namespace Tcms.Identity.UnitTests;

/// <summary>Plan 034's refusals that need no database: Manager is one person on one project, and only a project grant changes.</summary>
[TestFixture]
public sealed class RoleGrantRulesTests
{
    private static readonly Guid Id = Guid.Parse("01938a00-0000-7000-8000-0000000000b1");
    private static readonly Guid Company = Guid.Parse("01938a00-0000-7000-8000-0000000000b2");
    private static readonly Guid Subject = Guid.Parse("01938a00-0000-7000-8000-0000000000b3");
    private static readonly Guid Project = Guid.Parse("01938a00-0000-7000-8000-0000000000b4");
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public void Should_RefuseManager_When_ItIsForATeamOrTheWholeCompany(bool team, bool companyWide)
    {
        var error = RoleGrantRules.ManagerError(Role.ManagerId, team ? Subject : null, companyWide ? null : Project);

        Assert.That(error, Is.EqualTo("Manager is for one person on one project. Choose Member instead."));
    }

    [Test]
    public void Should_AllowManager_When_ItIsForAPersonOnOneProject()
    {
        Assert.That(RoleGrantRules.ManagerError(Role.ManagerId, null, Project), Is.Null);
    }

    [Test]
    public void Should_AllowMember_When_ItIsForATeamAcrossTheCompany()
    {
        Assert.That(RoleGrantRules.ManagerError(Role.MemberId, Subject, null), Is.Null);
    }

    [Test]
    public void Should_AskForARole_When_TheRoleAskedForIsNotOneToGrant()
    {
        var grant = RoleAssignment.ForUserOnProject(Id, Company, Role.MemberId, Subject, Project, null, Now);

        Assert.That(RoleGrantRules.ChangeError(Role.AgentId, null, grant), Is.EqualTo("Choose a role."));
    }

    [TestCase(RoleScope.Company)]
    [TestCase(RoleScope.System)]
    public void Should_AskForManagerOrMember_When_TheRoleIsNotAProjectRole(string scope)
    {
        var grant = RoleAssignment.ForUserOnProject(Id, Company, Role.MemberId, Subject, Project, null, Now);

        Assert.That(RoleGrantRules.ChangeError(Role.CompanyAdminId, scope, grant), Is.EqualTo("Choose Manager or Member."));
    }

    [Test]
    public void Should_KeepTheRole_When_TheGrantIsCompanyWide()
    {
        var grant = RoleAssignment.ForUserOnCompany(Id, Company, Role.MemberId, Subject, null, Now);

        Assert.That(
            RoleGrantRules.ChangeError(Role.MemberId, RoleScope.Project, grant),
            Is.EqualTo("A company-wide grant keeps its role. Remove it and grant another."));
    }

    [Test]
    public void Should_RefuseManager_When_ATeamsGrantIsPromoted()
    {
        var grant = RoleAssignment.ForTeamOnProject(Id, Company, Role.MemberId, Subject, Project, null, Now);

        Assert.That(
            RoleGrantRules.ChangeError(Role.ManagerId, RoleScope.Project, grant),
            Is.EqualTo("Manager is for one person on one project. Choose Member instead."));
    }

    [Test]
    public void Should_AllowTheChange_When_APersonsProjectGrantIsPromoted()
    {
        var grant = RoleAssignment.ForUserOnProject(Id, Company, Role.MemberId, Subject, Project, null, Now);

        Assert.That(RoleGrantRules.ChangeError(Role.ManagerId, RoleScope.Project, grant), Is.Null);
    }
}
