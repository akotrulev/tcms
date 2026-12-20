using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Server.Seeding;
using Role = Tcms.Identity.Persistence.Role;

namespace Tcms.Server.UnitTests.Seeding;

[TestFixture]
public sealed class DemoCompanySeederTests
{
    private static readonly Guid Admin = Ids.Of("admin");

    private SeedingWorld world = null!;
    private IDemoProjectSeeder content = null!;
    private DemoSeedReport report = null!;

    [SetUp]
    public void SetUp()
    {
        content = Substitute.For<IDemoProjectSeeder>();
        world = new SeedingWorld(content);
        report = new DemoSeedReport();
    }

    [TearDown]
    public async Task TearDown() => await world.DisposeAsync();

    [Test]
    public async Task Should_GrantCompanyWideOrPerProject_When_ThePlanSaysSo()
    {
        await SeedAsync();

        await world.Grants.Received(1).GrantAsync(
            Admin, new RoleAssignmentInput(null, Role.MemberId, null, Ids.Of("tester@northwind.test")), Arg.Any<CancellationToken>());
        await world.Grants.Received(1).GrantAsync(
            Admin,
            new RoleAssignmentInput(Ids.Of("MOB"), Role.ManagerId, null, Ids.Of("lead@northwind.test")),
            Arg.Any<CancellationToken>());
        Assert.That(report.Render(), Does.Contain("Aiko Tanaka — Member company-wide").And.Contain("Priya Raman — Manager on a project"));
    }

    [Test]
    public async Task Should_ActivateTheAdministrator_When_TheCompanyExistedWithTheInvitationUnredeemed()
    {
        world.Invitations.ReissueAsync(SeedingWorld.Provisioned(false, null).CompanyId, Admin, Admin, Arg.Any<CancellationToken>())
            .Returns(new InvitationIssue("http://tcms.test/accept-invitation?token=admin-secret", null, true));

        await SeedAsync(companyCreated: false);

        await world.Invitations.Received(1).AcceptAsync("admin-secret", DemoSeedPlan.Password, Arg.Any<CancellationToken>());
    }

    [TestCaseSource(nameof(DemoProjects))]
    public void Should_GrantOneManagerAndAMember_When_AProjectIsSeeded(string company, string project)
    {
        var spec = DemoSeedPlan.Companies.Single(candidate => candidate.Slug == company);

        var holders = spec.People.Where(person => person.ProjectKeys.Count == 0 || person.ProjectKeys.Contains(project)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(holders.Count(person => person.RoleName == DemoRoles.Manager && person.ProjectKeys.Count > 0), Is.EqualTo(1));
            Assert.That(holders.Count(person => person.RoleName == DemoRoles.Member), Is.GreaterThanOrEqualTo(1));
        });
    }

    private static IEnumerable<TestCaseData> DemoProjects() =>
        DemoSeedPlan.Companies.SelectMany(company => company.Projects.Select(project => new TestCaseData(company.Slug, project.Key)));

    [Test]
    public async Task Should_GiveEachProjectOnlyItsAuthors_When_ContentIsSeeded()
    {
        var casts = new Dictionary<string, DemoCast>();
        content.WhenForAnyArgs(seeder => seeder.SeedAsync(default!, default!, default, default, default!, default!, default))
            .Do(call => casts[call.Arg<DemoSeedPlan.ProjectSpec>().Key] = call.Arg<DemoCast>());

        await SeedAsync();

        Assert.Multiple(() =>
        {
            Assert.That(casts.Keys, Is.EqualTo(new[] { "WEB", "MOB", "PAY", "LEG" }));
            Assert.That(casts["MOB"].PeopleByEmail.Keys, Is.EqualTo(new[]
            {
                "lead@northwind.test", "engineer@northwind.test", "tester@northwind.test",
            }));
            Assert.That(casts["PAY"].PeopleByEmail.Keys, Is.EqualTo(new[] { "lead@northwind.test", "tester@northwind.test" }));
        });
        world.Store.Received(4).Forget();
    }

    [Test]
    public async Task Should_LeaveAProjectThatExists_When_ItsKeyIsTaken()
    {
        world.Store.ProjectIdByKeyAsync("WEB", Arg.Any<CancellationToken>()).Returns(Ids.Of("WEB"));

        await SeedAsync();

        await world.Projects.Received(3).CreateAsync(Admin, Arg.Any<ProjectBody>(), Arg.Any<CancellationToken>());
        Assert.That(report.Render(), Does.Not.Contain("project WEB —"));
    }

    [Test]
    public async Task Should_RefuseAndSeedNoContent_When_AProjectIsNotCreated()
    {
        world.Projects.CreateAsync(default, default!, default).ReturnsForAnyArgs(new ProjectWrite.Forbidden());

        await SeedAsync();

        Assert.Multiple(() =>
        {
            Assert.That(report.IsComplete, Is.False);
            Assert.That(report.Render(), Does.Contain("project WEB was refused: Forbidden"));
        });
        await content.DidNotReceiveWithAnyArgs().SeedAsync(default!, default!, default, default, default!, default!, default);
        await world.Projects.DidNotReceiveWithAnyArgs().SetArchivedAsync(default, default, default, default);
    }

    [Test]
    public async Task Should_NoteAndSkip_When_AnInviteIsRefused()
    {
        world.Invites.InviteAsync(default, default!, default).ReturnsForAnyArgs(new MembershipInvite.Forbidden());

        await SeedAsync();

        Assert.Multiple(() =>
        {
            Assert.That(report.IsComplete, Is.True);
            Assert.That(report.Render(), Does.Contain("could not invite lead@northwind.test: Forbidden"));
        });
        await world.Grants.DidNotReceiveWithAnyArgs().GrantAsync(default, default!, default);
    }

    [Test]
    public async Task Should_TakeTheUserOfAStandingInvite_When_NothingChanged()
    {
        world.Invites.InviteAsync(default, default!, default).ReturnsForAnyArgs(
            new MembershipInvite.Unchanged(Views.Of<UserInvitation>(new { user = new { id = Ids.Of("someone") } })));

        await SeedAsync();

        await world.Invitations.Received().ReissueAsync(
            Ids.Of("company"), Ids.Of("someone"), Admin, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_RedeemTheAdminsLinkAndEveryoneElses_When_TheCompanyIsNew()
    {
        await SeedAsync(link: "http://tcms.test/accept-invitation?token=admin-secret");

        await world.Invitations.Received(1).AcceptAsync("admin-secret", DemoSeedPlan.Password, Arg.Any<CancellationToken>());
        await world.Invitations.Received(3).AcceptAsync("secret", DemoSeedPlan.Password, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_AcceptNothing_When_EverybodyIsAlreadyActive()
    {
        world.Invitations.ReissueAsync(default, default, default, default)
            .ReturnsForAnyArgs(new InvitationIssue(null, null, false));

        await SeedAsync(link: "http://tcms.test/accept-invitation");

        await world.Invitations.DidNotReceiveWithAnyArgs().AcceptAsync(default, default, default);
    }

    [Test]
    public async Task Should_NoteTheReason_When_AnAcceptanceIsRefused()
    {
        world.Invitations.AcceptAsync(default, default, default)
            .ReturnsForAnyArgs(new InvitationAcceptance.Refused(InvitationRefusal.NotRedeemable, "gone"));

        await SeedAsync();

        Assert.That(report.Render(), Does.Contain("could not activate lead@northwind.test: NotRedeemable — gone"));
    }

    [Test]
    public async Task Should_NoteALink_When_ItCarriesNoToken()
    {
        world.Invitations.ReissueAsync(default, default, default, default)
            .ReturnsForAnyArgs(new InvitationIssue("http://tcms.test/accept-invitation", null, true));

        await SeedAsync();

        Assert.That(report.Render(), Does.Contain("the accept URL carried no token"));
    }

    [Test]
    public async Task Should_NoteARefusedGrantAndStaySilentOnAStandingOne_When_Granting()
    {
        world.Grants.GrantAsync(default, default!, default).ReturnsForAnyArgs(
            new RoleGrant.Existing(Views.Of<RoleAssignment>(new { })), new RoleGrant.Forbidden());

        await SeedAsync();

        Assert.Multiple(() =>
        {
            Assert.That(report.Render(), Does.Contain("could not grant Manager to lead@northwind.test: Forbidden"));
            Assert.That(report.Render(), Does.Not.Contain("Priya Raman — Manager"));
        });
    }

    [Test]
    public async Task Should_PutEverybodyInQualityAndTheTestersInTheSquad_When_TeamsAreMade()
    {
        await SeedAsync();

        var quality = Ids.Of("Quality Engineering");
        var squad = Ids.Of("Storefront Squad");
        await world.Teams.Received(1).PutMemberAsync(
            Admin, quality, Ids.Of("lead@northwind.test"), true, Arg.Any<CancellationToken>());
        await world.Teams.Received(3).PutMemberAsync(
            Admin, quality, Arg.Any<Guid>(), Arg.Any<bool?>(), Arg.Any<CancellationToken>());
        await world.Teams.Received(2).PutMemberAsync(
            Admin, squad, Arg.Any<Guid>(), Arg.Any<bool?>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_MakeNoSquad_When_QualityEngineeringIsRefused()
    {
        world.Teams.CreateAsync(default, default!, default).ReturnsForAnyArgs(new TeamWrite.Forbidden());

        await SeedAsync();

        await world.Teams.ReceivedWithAnyArgs(1).CreateAsync(default, default!, default);
        Assert.That(report.Render(), Does.Contain("team 'Quality Engineering' was not created (Forbidden)"));
    }

    [Test]
    public async Task Should_FillOnlyQualityEngineering_When_TheSquadIsRefused()
    {
        world.Teams.CreateAsync(default, default!, default).ReturnsForAnyArgs(
            new TeamWrite.Created(Views.Of<Team>(new { id = Ids.Of("Quality Engineering") })), new TeamWrite.Forbidden());

        await SeedAsync();

        await world.Teams.ReceivedWithAnyArgs(3).PutMemberAsync(default, default, default, default, default);
    }

    [Test]
    public async Task Should_ArchiveAfterTheContent_When_ThePlanArchivesAProject()
    {
        await SeedAsync();

        Received.InOrder(() =>
        {
            _ = content.SeedAsync(
                Arg.Any<DemoCast>(),
                DemoSeedPlan.Northwind.Projects[3],
                Ids.Of("LEG"),
                false,
                report,
                "label",
                Arg.Any<CancellationToken>());
            _ = world.Projects.SetArchivedAsync(Admin, Ids.Of("LEG"), Arg.Any<ProjectArchiveBody>(), Arg.Any<CancellationToken>());
        });
        Assert.That(report.Render(), Does.Contain("project LEG archived"));
    }

    [Test]
    public async Task Should_NameThePlansManager_When_AProjectIsCreated()
    {
        await SeedAsync();

        await world.Projects.Received(4).CreateAsync(
            Admin, Arg.Is<ProjectBody>(body => body.FirstManagerId == Ids.Of("lead@northwind.test")), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_NameNoFirstManager_When_TheManagerCouldNotBeInvited()
    {
        world.Invites.InviteAsync(default, default!, default).ReturnsForAnyArgs(new MembershipInvite.Forbidden());

        await SeedAsync();

        await world.Projects.Received(4).CreateAsync(
            Admin, Arg.Is<ProjectBody>(body => body.FirstManagerId == null), Arg.Any<CancellationToken>());
    }

    private async Task SeedAsync(string? link = null, bool companyCreated = true)
    {
        await using var scope = world.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DemoCompanySeeder>().SeedAsync(
            DemoSeedPlan.Northwind,
            SeedingWorld.Provisioned(companyCreated, link),
            false,
            report,
            "label",
            CancellationToken.None);
    }
}
