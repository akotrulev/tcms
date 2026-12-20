using Tcms.Identity.Persistence;

namespace Tcms.Identity.UnitTests;

/// <summary>The team and team-membership rows' factories and mutators.</summary>
[TestFixture]
public sealed class TeamBehaviourTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 11, 0, 0, TimeSpan.FromHours(2));
    private static readonly Guid Company = new("0000b600-0000-0000-0000-0000000000c1");
    private static readonly Guid TeamId = new("0000b600-0000-0000-0000-0000000000e1");
    private static readonly Guid Parent = new("0000b600-0000-0000-0000-0000000000e2");
    private static readonly Guid User = new("0000b600-0000-0000-0000-0000000000a1");

    [Test]
    public void Should_BumpTheVersionAndDetach_When_ATeamIsEditedWithNoParent()
    {
        var team = Team.Create(TeamId, Company, "Platform", "Owns it", Parent, Now);

        team.ApplyEdit("Platform", null, null, Now.AddHours(1));

        Assert.Multiple(() =>
        {
            Assert.That(team.ParentTeamId, Is.Null);
            Assert.That(team.Description, Is.Null);
            Assert.That(team.LockVersion, Is.EqualTo(1));
            Assert.That(team.UpdatedAt, Is.EqualTo(new DateTime(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc)));
            Assert.That(team.CreatedAt, Is.EqualTo(new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc)));
        });
    }

    [Test]
    public void Should_KeepJoinedAt_When_AMemberIsPromoted()
    {
        var membership = TeamMembership.Join(Company, TeamId, User, false, Now);

        membership.SetLead(true);

        Assert.Multiple(() =>
        {
            Assert.That(membership.IsLead, Is.True);
            Assert.That(membership.JoinedAt, Is.EqualTo(new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc)));
        });
    }
}
