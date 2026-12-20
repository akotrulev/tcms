using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.TwoRoles;

/// <summary>
/// AC6 and AC7 of <c>docs/specs/2026-12-12-two-project-roles-design.md</c>: a project keeps its last direct user Manager,
/// for every caller, and only a removal from the company leaves it with none (TP-010, TP-037–TP-040, TP-042).
/// </summary>
[TestFixture]
public sealed class LastManagerTests : TwoRolesTest
{
    private const string HoldTheProject = "SELECT id FROM project WHERE id = @run FOR UPDATE";

    private static readonly TestCaseData[] Callers =
    [
        new TestCaseData((Func<TwoRolesWorld, Person>)(world => world.Mara)).SetArgDisplayNames("the Manager"),
        new TestCaseData((Func<TwoRolesWorld, Person>)(world => world.Ada)).SetArgDisplayNames("a Company Admin"),
    ];

    [TestCaseSource(nameof(Callers))]
    [Category("AC6"), Category("TP-037"), Category("TC-ROLE-052")]
    public async Task Should_Answer409LastManager_When_TheOnlyManagerIsDemoted(Func<TwoRolesWorld, Person> caller)
    {
        var response = await Api.RoleAssignments(caller(World).Session).ChangeRawAsync(
            World.MaraGrant, new RoleAssignmentChange(RoleIds.Member), Cancellation);

        var held = await Api.RoleAssignments(World.Ada.Session).ListAsync(World.Alpha, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("last-manager"));
            Assert.That(held.Single(grant => grant.Id == World.MaraGrant).Role.Id, Is.EqualTo(RoleIds.Manager));
        });
    }

    [TestCaseSource(nameof(Callers))]
    [Category("AC6"), Category("TP-038"), Category("TC-ROLE-053")]
    public async Task Should_Answer409LastManager_When_TheOnlyManagersGrantIsRevoked(Func<TwoRolesWorld, Person> caller)
    {
        var response = await Api.RoleAssignments(caller(World).Session).RevokeRawAsync(World.MaraGrant, Cancellation);

        var exists = await Access.GrantExistsAsync(World.Company, World.MaraGrant, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(exists, Is.True, "the only Manager's grant");
        });
    }

    [Test, Category("AC6"), Category("AC4"), Category("TP-039"), Category("TC-ROLE-054")]
    public async Task Should_KeepTheSecondManagerToo_When_TheFirstOfTwoIsGoneAndOnlyMembersRemain()
    {
        var ninaGrant = await Seed.ProjectGrantAsync(World.Company, RoleIds.Manager, World.Nina.Id, World.Alpha, Cancellation);
        var guild = await Seed.TeamAsync(World.Company, "QA Guild", Cancellation);
        await Seed.TeamProjectGrantAsync(World.Company, RoleIds.Member, guild, World.Alpha, Cancellation);
        await Seed.CompanyGrantAsync(World.Company, RoleIds.Member, World.Bruno.Id, Cancellation);
        var grants = Api.RoleAssignments(World.Ada.Session);

        var firstOfTwo = await grants.RevokeRawAsync(ninaGrant, Cancellation);
        var lastRevoked = await grants.RevokeRawAsync(World.MaraGrant, Cancellation);
        var lastDemoted = await grants.ChangeRawAsync(World.MaraGrant, new RoleAssignmentChange(RoleIds.Member), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(firstOfTwo.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), firstOfTwo.Content);
            Assert.That(lastRevoked.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), lastRevoked.Content);
            Assert.That(lastDemoted.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), lastDemoted.Content);
        });
    }

    [Test, Category("AC6"), Category("AC7"), Category("TP-040"), Category("TC-ROLE-061")]
    public async Task Should_NotCountARemovedPersonsGrant_When_TheRemainingManagerIsDemoted()
    {
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Manager, World.Nina.Id, World.Alpha, Cancellation);
        var removed = await Api.Users(World.Ada.Session).RemoveRawAsync(World.Nina.Id, Cancellation);
        var grants = Api.RoleAssignments(World.Ada.Session);

        var demoted = await grants.ChangeRawAsync(World.MaraGrant, new RoleAssignmentChange(RoleIds.Member), Cancellation);
        var held = await grants.ListAsync(World.Alpha, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            Assert.That(demoted.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), demoted.Content);
            Assert.That(held.Select(grant => grant.User?.Id), Does.Not.Contain(World.Nina.Id));
        });
    }

    [Test, Category("AC7"), Category("TP-010"), Category("TC-ROLE-012")]
    public async Task Should_ListNoManagerAndAcceptANewOne_When_ACompanyAdminRemovesTheOnlyManagerFromTheCompany()
    {
        var removed = await Api.Users(World.Ada.Session).RemoveRawAsync(World.Mara.Id, Cancellation);
        var grants = Api.RoleAssignments(World.Ada.Session);

        var without = await grants.ListAsync(World.Alpha, Cancellation);
        var named = await grants.GrantRawAsync(
            new RoleAssignmentInput(projectId: World.Alpha, roleId: RoleIds.Manager, teamId: null, userId: World.Nina.Id), Cancellation);
        var saved = await Api.Projects(World.Nina.Session).SaveSettingsRawAsync(
            World.Alpha, SettingsBodies.OnePeerReview(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            Assert.That(without.Select(grant => grant.Role.Id), Does.Not.Contain(RoleIds.Manager));
            Assert.That(named.StatusCode, Is.EqualTo(HttpStatusCode.Created), named.Content);
            Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.OK), saved.Content);
        });
    }

    [Test, Category("AC6"), Category("TP-042"), Category("TC-ROLE-068")]
    public async Task Should_LeaveExactlyOneManager_When_TwoManagersDemoteEachOtherAtOnce()
    {
        var ninaGrant = await Seed.ProjectGrantAsync(World.Company, RoleIds.Manager, World.Nina.Id, World.Alpha, Cancellation);
        await using var project = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, World.Alpha, HoldTheProject, Cancellation);

        var both = Task.WhenAll(
            Api.RoleAssignments(World.Mara.Session).ChangeRawAsync(ninaGrant, new RoleAssignmentChange(RoleIds.Member), Cancellation),
            Api.RoleAssignments(World.Nina.Session).ChangeRawAsync(World.MaraGrant, new RoleAssignmentChange(RoleIds.Member), Cancellation));
        await project.AwaitWaitersAsync(2, both, Cancellation);
        await project.CommitAsync(Cancellation);
        var answers = await both;

        var held = await Api.RoleAssignments(World.Ada.Session).ListAsync(World.Alpha, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(answers.Select(answer => answer.StatusCode), Is.All.LessThan(HttpStatusCode.InternalServerError));
            Assert.That(answers.Count(answer => answer.StatusCode == HttpStatusCode.OK), Is.EqualTo(1));
            Assert.That(held.Count(grant => grant.Role.Id == RoleIds.Manager), Is.EqualTo(1));
        });
    }

    [Test, Category("AC6"), Category("TP-042"), Category("TC-ROLE-068")]
    public async Task Should_LeaveExactlyOneManager_When_TwoManagersRemoveEachOtherAtOnce()
    {
        var ninaGrant = await Seed.ProjectGrantAsync(World.Company, RoleIds.Manager, World.Nina.Id, World.Alpha, Cancellation);
        await using var project = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, World.Alpha, HoldTheProject, Cancellation);

        var both = Task.WhenAll(
            Api.RoleAssignments(World.Mara.Session).RevokeRawAsync(ninaGrant, Cancellation),
            Api.RoleAssignments(World.Nina.Session).RevokeRawAsync(World.MaraGrant, Cancellation));
        await project.AwaitWaitersAsync(2, both, Cancellation);
        await project.CommitAsync(Cancellation);
        var answers = await both;

        var held = await Api.RoleAssignments(World.Ada.Session).ListAsync(World.Alpha, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(answers.Select(answer => answer.StatusCode), Is.All.LessThan(HttpStatusCode.InternalServerError));
            Assert.That(answers.Count(answer => answer.StatusCode == HttpStatusCode.NoContent), Is.EqualTo(1));
            Assert.That(held.Count(grant => grant.Role.Id == RoleIds.Manager), Is.EqualTo(1));
        });
    }
}
