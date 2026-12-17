namespace Tcms.Identity.UnitTests;

/// <summary>
/// Which one role name a person acts under on a project. Ported from
/// <c>backend/src/test/java/com/tcms/identity/EffectiveRoleNamesTest.java</c>, its three nested groups as name prefixes.
/// </summary>
[TestFixture]
public sealed class EffectiveRoleNamesTests
{
    private static readonly Guid Alice = new("0000ec00-0000-0000-0000-0000000000a1");
    private static readonly Guid Bob = new("0000ec00-0000-0000-0000-0000000000b1");
    private static readonly Guid North = new("0000ec00-0000-0000-0000-0000000000f1");
    private static readonly Guid South = new("0000ec00-0000-0000-0000-0000000000f2");
    private static readonly Guid QaTeam = new("0000ec00-0000-0000-0000-0000000000e1");

    private static ProjectRoleName Named(Guid user, Guid project, string role, long permissions, string via, Guid? team) =>
        new() { UserId = user, ProjectId = project, RoleName = role, PermissionCount = permissions, Via = via, TeamId = team };

    private static InheritedRoleName Inherited(Guid user, string role, long permissions) =>
        new() { UserId = user, RoleName = role, PermissionCount = permissions };

    [Test]
    public void TheOverride_Should_NameTheProjectsGrant_When_AStrongerRoleIsInherited()
    {
        var names = EffectiveRoleNames.Of([Named(Alice, North, "Viewer", 2, "DIRECT", null)], [Inherited(Alice, "Test Lead", 31)]);

        Assert.That(names.On(Alice, North), Is.EqualTo("Viewer"), "§A1.1 replaces, it does not union");
    }

    [Test]
    public void TheOverride_Should_NameTheInheritedRole_When_NoGrantNamesTheProject()
    {
        var names = EffectiveRoleNames.Of([Named(Alice, North, "Viewer", 2, "DIRECT", null)], [Inherited(Alice, "Test Lead", 31)]);

        Assert.That(names.On(Alice, South), Is.EqualTo("Test Lead"));
    }

    [Test]
    public void TheOverride_Should_NameNothing_When_NoGrantOfEitherKindExists()
    {
        var names = EffectiveRoleNames.Of([], []);

        Assert.That(names.On(Alice, North), Is.Null, "not a placeholder and not an empty string");
    }

    [Test]
    public void TheOverride_Should_ResolvePeopleIndependently_When_OnlyOneHasAnOverride()
    {
        var names = EffectiveRoleNames.Of([Named(Alice, North, "Viewer", 2, "DIRECT", null)], [Inherited(Bob, "Test Lead", 31)]);

        Assert.Multiple(() =>
        {
            Assert.That(names.On(Alice, South), Is.Null);
            Assert.That(names.On(Bob, North), Is.EqualTo("Test Lead"));
        });
    }

    [Test]
    public void TheRanking_Should_NameTheStrongerRole_When_TwoGrantsNameOneProjectInEitherOrder()
    {
        var weakFirst = EffectiveRoleNames.Of(
            [Named(Alice, North, "Viewer", 2, "DIRECT", null), Named(Alice, North, "Test Lead", 31, "TEAM", QaTeam)], []);
        var strongFirst = EffectiveRoleNames.Of(
            [Named(Alice, North, "Test Lead", 31, "TEAM", QaTeam), Named(Alice, North, "Viewer", 2, "DIRECT", null)], []);

        Assert.Multiple(() =>
        {
            Assert.That(weakFirst.On(Alice, North), Is.EqualTo("Test Lead"));
            Assert.That(strongFirst.On(Alice, North), Is.EqualTo("Test Lead"));
        });
    }

    [Test]
    public void TheRanking_Should_ReadViaFromTheWinningGrant_When_TwoGrantsNameOneProject()
    {
        var names = EffectiveRoleNames.Of(
            [Named(Alice, North, "Viewer", 2, "DIRECT", null), Named(Alice, North, "Test Lead", 31, "TEAM", QaTeam)], []);

        var winner = names.NamedGrantOn(Alice, North);

        Assert.Multiple(() =>
        {
            Assert.That(winner?.Via, Is.EqualTo("TEAM"));
            Assert.That(winner?.TeamId, Is.EqualTo(QaTeam));
        });
    }

    [Test]
    public void TheRanking_Should_BreakOnTheName_When_TwoRolesAreEquallyStrong()
    {
        var oneOrder = EffectiveRoleNames.Of(
            [Named(Alice, North, "Alpha Role", 7, "DIRECT", null), Named(Alice, North, "Zulu Role", 7, "TEAM", QaTeam)], []);
        var theOther = EffectiveRoleNames.Of(
            [Named(Alice, North, "Zulu Role", 7, "TEAM", QaTeam), Named(Alice, North, "Alpha Role", 7, "DIRECT", null)], []);

        Assert.Multiple(() =>
        {
            Assert.That(oneOrder.On(Alice, North), Is.EqualTo("Zulu Role"));
            Assert.That(theOther.On(Alice, North), Is.EqualTo("Zulu Role"), "stable between requests");
        });
    }

    [Test]
    public void TheRanking_Should_RankInheritedGrantsTheSameWay_When_TwoAreHeld()
    {
        var names = EffectiveRoleNames.Of([], [Inherited(Alice, "Viewer", 2), Inherited(Alice, "Test Lead", 31)]);

        Assert.That(names.On(Alice, North), Is.EqualTo("Test Lead"));
    }

    [Test]
    public void TheRanking_Should_KeepTheStrongerInherited_When_TheWeakerComesSecond()
    {
        var names = EffectiveRoleNames.Of([], [Inherited(Alice, "Test Lead", 31), Inherited(Alice, "Viewer", 2)]);

        Assert.That(names.On(Alice, North), Is.EqualTo("Test Lead"));
    }

    [Test]
    public void ForPerson_Should_OmitTheProject_When_ItHasNoName()
    {
        var names = EffectiveRoleNames.Of([Named(Alice, North, "Viewer", 2, "DIRECT", null)], []);

        Assert.That(names.ForPerson(Alice, [North, South]),
            Is.EquivalentTo(new Dictionary<Guid, string> { [North] = "Viewer" }), "absent rather than null");
    }

    [Test]
    public void ForPerson_Should_AnswerOnlyTheProjectsAsked_When_ARoleIsInherited()
    {
        var names = EffectiveRoleNames.Of([], [Inherited(Alice, "Test Lead", 31)]);

        Assert.Multiple(() =>
        {
            Assert.That(names.ForPerson(Alice, [North]).Keys, Is.EquivalentTo(new[] { North }));
            Assert.That(names.ForPerson(Alice, []), Is.Empty, "it invents no entries");
        });
    }
}
