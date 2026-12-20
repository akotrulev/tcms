using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Acceptance.TwoRoles;

/// <summary>
/// AC5 and AC14 of <c>docs/specs/2026-12-12-two-project-roles-design.md</c>: inviting a person onto a project by email, and
/// joining a company by itself giving no project (TP-007, TP-028–TP-030, TP-043, TP-055's invitation fields).
/// </summary>
[TestFixture]
public sealed class ProjectInvitationTests : TwoRolesTest
{
    private const string Password = "a-long-enough-password";
    private const string HoldTheProject = "SELECT id FROM project WHERE id = @run FOR UPDATE";
    private const string SsoClient = "tcms-client";
    private const string SsoSubject = "sub-new";

    private static readonly TestCaseData[] RefusedFields =
    [
        new TestCaseData("dana@", "Dana Reed", "email").SetArgDisplayNames("a malformed address"),
        new TestCaseData(new string('a', 309) + "@acme.test.x", "Dana Reed", "email").SetArgDisplayNames("a 321 character address"),
        new TestCaseData("dana@acme.test", "", "displayName").SetArgDisplayNames("an empty name"),
        new TestCaseData("dana@acme.test", new string('n', 201), "displayName").SetArgDisplayNames("a 201 character name"),
    ];

    private static readonly TestCaseData[] NameBoundaries =
    [
        new TestCaseData(new string('n', 1)).SetArgDisplayNames("1 character"),
        new TestCaseData(new string('n', 200)).SetArgDisplayNames("200 characters"),
    ];

    [Test, Category("AC5"), Category("AC4"), Category("AC14"), Category("TP-007"), Category("TC-ROLE-004")]
    public async Task Should_SeeOnlyThatProjectAndRunItOncePromoted_When_AnInvitedPersonAccepts()
    {
        var email = NewAddress("dana");
        var invited = await Api.ProjectInvitations(World.Mara.Session).InviteAsync(
            World.Alpha, new ProjectInvitationInput(displayName: "Dana Reed", email: email), HttpStatusCode.Created, Cancellation);
        var secret = SecretMint.Invitation();
        await Seed.SpendInvitationAsync(World.Company, invited.User.Id, Cancellation);
        await Seed.InvitationAsync(World.Company, invited.User.Id, secret, TargetNow.AddDays(7), Cancellation);
        var accepted = await Api.Auth.AcceptInvitationRawAsync(
            secret.Secret, new InvitationAcceptDto { Password = Password }, Cancellation);
        var dana = (await Api.Auth.LoginAsync(
            new LoginRequestDto { Email = email, Password = Password }, HttpStatusCode.OK, Cancellation)).Token;
        var change = SettingsBodies.OnePeerReview();

        var projects = await Api.Projects(dana).ListAsync(Cancellation);
        var beta = await Api.Projects(dana).GetRawAsync(World.Beta, Cancellation);
        var asMember = await Api.Projects(dana).SaveSettingsRawAsync(World.Alpha, change, Cancellation);
        await Api.RoleAssignments(World.Mara.Session).ChangeAsync(
            invited.Id, new RoleAssignmentChange(RoleIds.Manager), HttpStatusCode.OK, Cancellation);
        var asManager = await Api.Projects(dana).SaveSettingsRawAsync(World.Alpha, change, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), accepted.Content);
            Assert.That(projects.Select(project => project.Id), Is.EqualTo(new[] { World.Alpha }));
            Assert.That(beta.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), beta.Content);
            Assert.That(asMember.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), asMember.Content);
            Assert.That(asManager.StatusCode, Is.EqualTo(HttpStatusCode.OK), asManager.Content);
        });
    }

    [Test, Category("AC5"), Category("TP-028"), Category("TC-ROLE-034")]
    public async Task Should_AnswerANewAddressAndAnExistingAccountAlike_When_Invited()
    {
        var vertex = await People.CompanyAsync("Vertex");
        var vic = await People.PersonAsync(vertex, "Vic");
        var invitations = Api.ProjectInvitations(World.Mara.Session);

        var unknown = await invitations.InviteRawAsync(
            World.Alpha, new ProjectInvitationInput(displayName: "Sam Lee", email: NewAddress("new")), Cancellation);
        var elsewhere = await invitations.InviteRawAsync(
            World.Alpha, new ProjectInvitationInput(displayName: "Sam Lee", email: vic.Email), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.Created), unknown.Content);
            Assert.That(elsewhere.StatusCode, Is.EqualTo(HttpStatusCode.Created), elsewhere.Content);
        });
        var newBody = ApiClient.Deserialize<ProjectInvitation>(unknown);
        var existingBody = ApiClient.Deserialize<ProjectInvitation>(elsewhere);
        Assert.Multiple(() =>
        {
            Assert.That(new ServedJson(elsewhere.Content!).Names(), Is.EquivalentTo(new ServedJson(unknown.Content!).Names()));
            Assert.That(new ServedJson(elsewhere.Content!).NamesAt("user"), Is.EquivalentTo(new ServedJson(unknown.Content!).NamesAt("user")));
            Assert.That(existingBody.Status, Is.EqualTo(ProjectInvitationStatus.INVITED));
            Assert.That(newBody.Status, Is.EqualTo(ProjectInvitationStatus.INVITED));
            Assert.That(existingBody.User.DisplayName, Is.EqualTo("Sam Lee"));
            Assert.That(newBody.User.DisplayName, Is.EqualTo("Sam Lee"));
            Assert.That(existingBody.Role.Id, Is.EqualTo(RoleIds.Member));
            Assert.That(newBody.Role.Id, Is.EqualTo(RoleIds.Member));
            Assert.That(existingBody.ProjectId, Is.EqualTo(World.Alpha));
            Assert.That(existingBody.ProjectName, Is.EqualTo(newBody.ProjectName));
            Assert.That(elsewhere.Content, Does.Not.Contain("Vertex").And.Not.Contain("Vic\""));
        });
    }

    [Test, Category("AC5"), Category("TP-028"), Category("TC-ROLE-034")]
    public async Task Should_Answer200AndLeaveTheLink_When_AnInvitationIsAlreadyPending()
    {
        var invitations = Api.ProjectInvitations(World.Mara.Session);
        var input = new ProjectInvitationInput(displayName: "Sam Lee", email: NewAddress("pending"));
        var first = await invitations.InviteAsync(World.Alpha, input, HttpStatusCode.Created, Cancellation);
        var link = await Access.OutstandingInvitationIdsAsync(World.Company, first.User.Id, Cancellation);

        var again = await invitations.InviteAsync(World.Alpha, input, HttpStatusCode.OK, Cancellation);

        var after = await Access.OutstandingInvitationIdsAsync(World.Company, first.User.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(again.Id, Is.EqualTo(first.Id));
            Assert.That(after, Is.EqualTo(link));
        });
    }

    [Test, Category("AC5"), Category("TP-028"), Category("TC-ROLE-034")]
    public async Task Should_Answer201WithAFreshLink_When_TheInvitationHasExpired()
    {
        var invitations = Api.ProjectInvitations(World.Mara.Session);
        var input = new ProjectInvitationInput(displayName: "Sam Lee", email: NewAddress("expired"));
        var first = await invitations.InviteAsync(World.Alpha, input, HttpStatusCode.Created, Cancellation);
        var link = await Access.OutstandingInvitationIdsAsync(World.Company, first.User.Id, Cancellation);
        await Seed.ExpireInvitationAsync(World.Company, first.User.Id, TargetNow.AddDays(-1), Cancellation);

        var again = await invitations.InviteAsync(World.Alpha, input, HttpStatusCode.Created, Cancellation);

        var after = await Access.OutstandingInvitationIdsAsync(World.Company, first.User.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(again.Id, Is.EqualTo(first.Id));
            Assert.That(after, Is.Not.EqualTo(link));
        });
    }

    [Test, Category("AC5"), Category("TP-028"), Category("TC-ROLE-034")]
    public async Task Should_Answer200Active_When_TheInviteeIsAlreadyAMember()
    {
        var joined = await Api.ProjectInvitations(World.Mara.Session).InviteAsync(
            World.Alpha, new ProjectInvitationInput(displayName: "Sam Lee", email: World.Nina.Email), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(joined.Status, Is.EqualTo(ProjectInvitationStatus.ACTIVE));
            Assert.That(joined.User.Id, Is.EqualTo(World.Nina.Id));
            Assert.That(joined.Role.Id, Is.EqualTo(RoleIds.Member));
        });
    }

    [Test, Category("AC5"), Category("TP-029"), Category("TC-ROLE-035")]
    public async Task Should_ReturnTheManagerGrantUnchanged_When_AManagerIsInvited()
    {
        var answered = await Api.ProjectInvitations(World.Ada.Session).InviteAsync(
            World.Alpha, new ProjectInvitationInput(displayName: "Mara", email: World.Mara.Email), HttpStatusCode.OK, Cancellation);

        var held = await Api.RoleAssignments(World.Ada.Session).ListAsync(World.Alpha, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(answered.Id, Is.EqualTo(World.MaraGrant));
            Assert.That(answered.Role.Id, Is.EqualTo(RoleIds.Manager));
            Assert.That(held.Count(grant => grant.User?.Id == World.Mara.Id), Is.EqualTo(1));
        });
    }

    [Test, Category("AC14"), Category("TP-030"), Category("TC-ROLE-036")]
    public async Task Should_SeeNoProject_When_APersonJoinsTheCompanyByInvitation()
    {
        var email = NewAddress("new");
        var invited = await Api.Users(World.Ada.Session).InviteAsync(
            new UserInvitationInput("New Joiner", email), HttpStatusCode.Created, Cancellation);
        var secret = SecretMint.Invitation();
        await Seed.SpendInvitationAsync(World.Company, invited.User.Id, Cancellation);
        await Seed.InvitationAsync(World.Company, invited.User.Id, secret, TargetNow.AddDays(7), Cancellation);
        var accepted = await Api.Auth.AcceptInvitationRawAsync(
            secret.Secret, new InvitationAcceptDto { Password = Password }, Cancellation);
        var joiner = (await Api.Auth.LoginAsync(
            new LoginRequestDto { Email = email, Password = Password }, HttpStatusCode.OK, Cancellation)).Token;

        var projects = await Api.Projects(joiner).ListAsync(Cancellation);
        var alpha = await Api.Projects(joiner).GetRawAsync(World.Alpha, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), accepted.Content);
            Assert.That(projects, Is.Empty);
            Assert.That(alpha.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), alpha.Content);
        });
    }

    [Test, Category("AC14"), Category("TP-030"), Category("TC-ROLE-036")]
    public async Task Should_SeeNoProject_When_APersonSignsInThroughSsoForTheFirstTime()
    {
        await using var issuer = await StubOidcIssuer.StartAsync(Suite.Target, Suite.App.Time, Cancellation);
        var provider = await Seed.OidcProviderAsync(
            World.Company, issuer.Issuer, SsoClient, "stub-secret", Suite.App.ProviderSecretKey, enabled: true, Cancellation);
        await Seed.JitProvisioningAsync(World.Company, provider, Cancellation);
        var authorize = await Api.Sso.AuthorizeAsync(provider, Cancellation);
        issuer.WillIssue(SsoClient, SsoSubject, NewAddress("sso"), true, authorize.QueryValue("nonce"));

        var landing = await Api.Sso.CallbackAsync(authorize.QueryValue("state"), "any-code", Cancellation);
        var joiner = landing.Fragment["token"];
        var projects = await Api.Projects(joiner).ListAsync(Cancellation);
        var alpha = await Api.Projects(joiner).GetRawAsync(World.Alpha, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(projects, Is.Empty);
            Assert.That(alpha.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), alpha.Content);
        });
    }

    [Test, Category("AC4"), Category("TP-043"), Category("TC-ROLE-070")]
    public async Task Should_MakeOneGrant_When_TheSameGrantIsSentTwiceAtOnce()
    {
        var grants = Api.RoleAssignments(World.Mara.Session);
        var input = new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Member, teamId: null, userId: World.Nina.Id);
        await using var project = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, World.Alpha, HoldTheProject, Cancellation);

        var both = Task.WhenAll(grants.GrantRawAsync(input, Cancellation), grants.GrantRawAsync(input, Cancellation));
        await project.AwaitWaitersAsync(2, both, Cancellation);
        await project.CommitAsync(Cancellation);
        var answers = await both;

        var held = await grants.ListAsync(World.Alpha, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(answers.Select(answer => answer.StatusCode), Is.All.LessThan(HttpStatusCode.InternalServerError));
            Assert.That(held.Count(grant => grant.User?.Id == World.Nina.Id), Is.EqualTo(1));
        });
    }

    [Test, Category("AC5"), Category("TP-043"), Category("TC-ROLE-070")]
    public async Task Should_MakeOneGrant_When_TheSameInvitationIsSentTwiceAtOnce()
    {
        var invitations = Api.ProjectInvitations(World.Mara.Session);
        var input = new ProjectInvitationInput(displayName: "Twin", email: NewAddress("twin"));
        await using var project = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, World.Alpha, HoldTheProject, Cancellation);

        var both = Task.WhenAll(
            invitations.InviteRawAsync(World.Alpha, input, Cancellation), invitations.InviteRawAsync(World.Alpha, input, Cancellation));
        await project.AwaitWaitersAsync(2, both, Cancellation);
        await project.CommitAsync(Cancellation);
        var answers = await both;

        var held = await Api.RoleAssignments(World.Ada.Session).ListAsync(World.Alpha, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(answers.Select(answer => answer.StatusCode), Is.All.LessThan(HttpStatusCode.InternalServerError));
            Assert.That(held.Count(grant => grant.User?.Email == input.Email), Is.EqualTo(1));
        });
    }

    [TestCaseSource(nameof(RefusedFields))]
    [Category("AC5"), Category("TP-055"), Category("TC-ROLE-071")]
    public async Task Should_Answer400OnTheFieldAndGrantNothing_When_AnInvitationFieldIsBad(string email, string name, string field)
    {
        var grantsBefore = await Access.GrantCountAsync(World.Company, Cancellation);

        var response = await Api.ProjectInvitations(World.Mara.Session).InviteRawAsync(
            World.Alpha, new ProjectInvitationInput(displayName: name, email: email), Cancellation);

        var grantsAfter = await Access.GrantCountAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { field }));
            Assert.That(grantsAfter, Is.EqualTo(grantsBefore));
        });
    }

    [TestCaseSource(nameof(NameBoundaries))]
    [Category("AC5"), Category("TP-055"), Category("TC-ROLE-071")]
    public async Task Should_AcceptTheInvitation_When_TheNameIsOnABoundary(string name)
    {
        var invited = await Api.ProjectInvitations(World.Mara.Session).InviteAsync(
            World.Alpha, new ProjectInvitationInput(displayName: name, email: NewAddress("boundary")), HttpStatusCode.Created,
            Cancellation);

        Assert.That(invited.User.DisplayName, Is.EqualTo(name));
    }

    [Test, Category("AC5"), Category("TP-055"), Category("TC-ROLE-071")]
    public async Task Should_AcceptTheInvitation_When_TheAddressIs320Characters()
    {
        var local = $"{Ids.NewId():N}{new string('a', 32)}";
        var email = $"{local}@{new string('b', 63)}.{new string('c', 63)}.{new string('d', 63)}.{new string('e', 58)}.test";

        var invited = await Api.ProjectInvitations(World.Mara.Session).InviteAsync(
            World.Alpha, new ProjectInvitationInput(displayName: "Long Address", email: email), HttpStatusCode.Created, Cancellation);

        Assert.That(invited.User.Email, Has.Length.EqualTo(320));
    }

    [Test, Category("AC2"), Category("AC5"), Category("TP-055"), Category("TC-ROLE-073")]
    public async Task Should_Answer403BeforeJudgingTheBody_When_AMemberInvites()
    {
        var response = await Api.ProjectInvitations(World.Milo.Session).InviteRawAsync(
            World.Alpha, new ProjectInvitationInput(displayName: "", email: "dana@"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
    }
}
