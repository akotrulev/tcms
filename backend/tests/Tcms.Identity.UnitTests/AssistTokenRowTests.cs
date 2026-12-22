using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using RoleEntity = Tcms.Identity.Persistence.Role;
using TokenEntity = Tcms.Identity.Persistence.ApiToken;

namespace Tcms.Identity.UnitTests;

/// <summary>The secretless rows AI work is audited under (plan 039 §2), and the address nobody may invite.</summary>
[TestFixture]
public sealed class AssistTokenRowTests
{
    private static readonly Guid Id = Guid.Parse("e3900000-0000-4000-8000-000000000010");
    private static readonly Guid Company = Guid.Parse("e3900000-0000-4000-8000-0000000000c0");
    private static readonly Guid Person = Guid.Parse("e3900000-0000-4000-8000-000000000001");
    private static readonly Guid Project = Guid.Parse("e3900000-0000-4000-8000-0000000000e0");
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void Should_BeAnOpenEndedAgentRowNamingPersonAndProject_When_MadeForTheInAppAssistant()
    {
        var row = TokenEntity.ForInAppAssistant(Id, Company, Person, Project, Now);

        Assert.Multiple(() =>
        {
            Assert.That(row.Name, Is.EqualTo($"In-app assistant {Person:D}/{Project:D}"));
            Assert.That(row.Purpose, Is.EqualTo(ApiTokenPurpose.InAppAssistant));
            Assert.That(row.RoleId, Is.EqualTo(RoleEntity.AgentId));
            Assert.That(row.OwnerId, Is.EqualTo(Person));
            Assert.That(row.ProjectId, Is.EqualTo(Project));
            Assert.That(row.TokenPrefix, Is.EqualTo("ai"));
            Assert.That(row.ExpiresAt, Is.Null);
        });
    }

    [Test]
    public void Should_WriteADashForNoProject_When_TheAssistantIsUnbound() =>
        Assert.That(
            TokenEntity.ForInAppAssistant(Id, Company, Person, null, Now).Name,
            Is.EqualTo($"In-app assistant {Person:D}/-"));

    [Test]
    public void Should_BeOwnedByTheServerAgentAccountAndPinned_When_MadeForAServerAgent()
    {
        var row = TokenEntity.ForServerAgent(Id, Company, Project, Now);

        Assert.Multiple(() =>
        {
            Assert.That(row.Name, Is.EqualTo($"Server agent {Project:D}"));
            Assert.That(row.Purpose, Is.EqualTo(ApiTokenPurpose.ServerAgent));
            Assert.That(row.OwnerId, Is.EqualTo(ServerAgentAccount.UserId));
            Assert.That(row.ProjectId, Is.EqualTo(Project));
            Assert.That(row.RoleId, Is.EqualTo(RoleEntity.AgentId));
        });
    }

    [TestCase("server-agent@system.invalid")]
    [TestCase("Server-Agent@System.Invalid")]
    public void Should_RefuseTheInvitation_When_TheAddressIsTheServerAgents(string email)
    {
        var errors = MembershipInviteService.Validate(new UserInvitationInput("Server agent", email));

        Assert.That(errors?["email"], Is.EqualTo(new[] { "That address is reserved by the system and cannot be invited." }));
    }
}
