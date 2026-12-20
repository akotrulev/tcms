using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using IssuedApiTokenView = Tcms.Http.Contract.IssuedApiToken;
using PersistedRole = Tcms.Identity.Persistence.Role;
using TokenView = Tcms.Http.Contract.ApiToken;
using WireRole = Tcms.Http.Contract.Role;
using WireRoleAssignment = Tcms.Http.Contract.RoleAssignment;

namespace Tcms.Identity.UnitTests;

/// <summary>Plan 034: how a role change, a revoke, a project invitation and a CI credential write become responses.</summary>
[TestFixture]
public sealed class ProjectAccessRenderingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Company = Guid.Parse("01938a00-0000-7000-8000-0000000000c1");
    private static readonly Guid Person = Guid.Parse("01938a00-0000-7000-8000-0000000000c2");
    private static readonly Guid Project = Guid.Parse("01938a00-0000-7000-8000-0000000000c3");
    private static readonly Guid Grant = Guid.Parse("01938a00-0000-7000-8000-0000000000c4");

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> SomeErrors =
        new Dictionary<string, IReadOnlyList<string>> { ["roleId"] = ["Choose a role."] };

    private static IEnumerable<TestCaseData> ChangeOutcomes()
    {
        yield return new TestCaseData(new RoleChange.Changed(View()), 200).SetName("Change_Changed_200");
        yield return new TestCaseData(new RoleChange.Invalid(SomeErrors), 400).SetName("Change_Invalid_400");
        yield return new TestCaseData(new RoleChange.LastManager("Mara"), 409).SetName("Change_LastManager_409");
        yield return new TestCaseData(new RoleChange.Forbidden(), 403).SetName("Change_Forbidden_403");
        yield return new TestCaseData(new RoleChange.NotFound(), 404).SetName("Change_NotFound_404");
    }

    private static IEnumerable<TestCaseData> RevokeOutcomes()
    {
        yield return new TestCaseData(new RoleRevocation.Revoked(), 204).SetName("Revoke_Revoked_204");
        yield return new TestCaseData(new RoleRevocation.SelfLockout(), 400).SetName("Revoke_SelfLockout_400");
        yield return new TestCaseData(new RoleRevocation.LastManager("Mara"), 409).SetName("Revoke_LastManager_409");
        yield return new TestCaseData(new RoleRevocation.Forbidden(), 403).SetName("Revoke_Forbidden_403");
        yield return new TestCaseData(new RoleRevocation.NotFound(), 404).SetName("Revoke_NotFound_404");
    }

    private static IEnumerable<TestCaseData> InviteOutcomes()
    {
        yield return new TestCaseData(new ProjectInvite.Invited(InvitationOf(MembershipStatus.Invited)), 201).SetName("Invite_Invited_201");
        yield return new TestCaseData(new ProjectInvite.Unchanged(InvitationOf(MembershipStatus.Active)), 200).SetName("Invite_Unchanged_200");
        yield return new TestCaseData(new ProjectInvite.Invalid(SomeErrors), 400).SetName("Invite_Invalid_400");
    }

    private static IEnumerable<TestCaseData> CredentialOutcomes()
    {
        yield return new TestCaseData(new ApiTokenOutcome.Issued(new IssuedApiTokenView("secret", Token())), 201).SetName("Credential_Issued_201");
        yield return new TestCaseData(new ApiTokenOutcome.Revoked(), 204).SetName("Credential_Revoked_204");
        yield return new TestCaseData(new ApiTokenOutcome.NotFound(), 404).SetName("Credential_NotFound_404");
        yield return new TestCaseData(new ApiTokenOutcome.Invalid(SomeErrors), 400).SetName("Credential_Invalid_400");
    }

    [TestCaseSource(nameof(ChangeOutcomes))]
    public void Should_AnswerTheStatus_When_ARoleChangeIsRendered(object outcome, int status)
    {
        Assert.That(StatusOf(AdminEndpoints.Render((RoleChange)outcome)), Is.EqualTo(status));
    }

    [TestCaseSource(nameof(RevokeOutcomes))]
    public void Should_AnswerTheStatus_When_ARevokeIsRendered(object outcome, int status)
    {
        Assert.That(StatusOf(AdminEndpoints.Render((RoleRevocation)outcome)), Is.EqualTo(status));
    }

    [TestCaseSource(nameof(InviteOutcomes))]
    public void Should_AnswerTheStatus_When_AProjectInvitationIsRendered(object outcome, int status)
    {
        Assert.That(StatusOf(ProjectInvitationEndpoints.Render((ProjectInvite)outcome)), Is.EqualTo(status));
    }

    [TestCaseSource(nameof(CredentialOutcomes))]
    public void Should_AnswerTheStatus_When_ACredentialWriteIsRendered(object outcome, int status)
    {
        Assert.That(StatusOf(ProjectCiCredentialEndpoints.Render((ApiTokenOutcome)outcome)), Is.EqualTo(status));
    }

    [Test]
    public void Should_NameTheOnlyManager_When_TheLastManagerIsRefused()
    {
        var problem = ((ProblemResult)AdminEndpoints.Render(new RoleRevocation.LastManager("Mara"))).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Type, Is.EqualTo("last-manager"));
            Assert.That(problem.Detail, Is.EqualTo("Mara is this project's only Manager. Make someone else Manager first."));
        });
    }

    [Test]
    public void Should_NameTheHeldRole_When_ASecondRoleIsRefused()
    {
        var problem = ProblemResults.AlreadyOnProject("Member").Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Type, Is.EqualTo("already-on-project"));
            Assert.That(problem.Detail, Is.EqualTo("Already on this project as Member."));
        });
    }

    [Test]
    public void Should_PutTheSecretInTheCreatedBody_When_ACredentialIsIssued()
    {
        var result = ProjectCiCredentialEndpoints.Render(
            new ApiTokenOutcome.Issued(new IssuedApiTokenView("tcms_pat_once", Token())));

        var body = ((Created<IssuedCiCredential>)result).Value;
        Assert.Multiple(() =>
        {
            Assert.That(body?.Secret, Is.EqualTo("tcms_pat_once"));
            Assert.That(body?.ProjectId, Is.EqualTo(Project));
            Assert.That(body?.RoleName, Is.EqualTo("Automation Service"));
        });
    }

    [Test]
    public void Should_RefuseTheView_When_ACredentialNamesNoProject()
    {
        Assert.That(() => ProjectCiCredentialService.ViewOf(Token(projectId: null)), Throws.InvalidOperationException);
    }

    [TestCase(MembershipStatus.Invited, ProjectInvitationStatus.INVITED)]
    [TestCase(MembershipStatus.Active, ProjectInvitationStatus.ACTIVE)]
    public void Should_ReportTheMembershipsStanding_When_AnInvitationIsViewed(string membership, ProjectInvitationStatus status)
    {
        Assert.That(InvitationOf(membership).Status, Is.EqualTo(status));
    }

    [Test]
    public void Should_RefuseTheView_When_TheGrantIsNotAPersonsOnAProject()
    {
        var companyWide = View() with { ProjectId = null };

        Assert.That(
            () => ProjectInviteService.ViewOf(companyWide, Membership(MembershipStatus.Active)),
            Throws.InvalidOperationException);
    }

    private static ProjectInvitation InvitationOf(string status) => ProjectInviteService.ViewOf(View(), Membership(status));

    private static CompanyMembership Membership(string status)
    {
        var membership = CompanyMembership.Invite(Company, Person, "Sam Lee", null, Now);
        if (status == MembershipStatus.Active)
        {
            membership.Accept(Now);
        }

        return membership;
    }

    private static WireRoleAssignment View() =>
        new(Now, null, Grant, Project, "Alpha", new WireRole(true, true, "Does a project's work.", PersistedRole.MemberId, RoleName.Member, [], Tcms.Http.Contract.RoleScope.PROJECT), null,
            new UserRef(null, "Sam Lee", "sam@example.test", Person));

    private static TokenView Token() => Token(Project);

    private static TokenView Token(Guid? projectId) =>
        new(Now, null, Grant, null, "CI", Person, projectId, null, PersistedRole.AutomationServiceId, "Automation Service", "tcms_pat_ab");

    private static int StatusOf(IResult result) =>
        ((IStatusCodeHttpResult)result).StatusCode ?? throw new InvalidOperationException("No status.");
}
