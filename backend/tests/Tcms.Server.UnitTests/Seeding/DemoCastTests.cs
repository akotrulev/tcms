using Tcms.Server.Seeding;

namespace Tcms.Server.UnitTests.Seeding;

[TestFixture]
public sealed class DemoCastTests
{
    private static readonly Guid Admin = new("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid Lead = new("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid Engineer = new("00000000-0000-0000-0000-00000000000c");
    private static readonly Guid Tester = new("00000000-0000-0000-0000-00000000000d");

    [Test]
    public void Should_PickEachPersonByRole_When_EverybodyIsOnTheProject()
    {
        var cast = Cast(("lead@a", Lead), ("engineer@a", Engineer), ("tester@a", Tester));

        Assert.That(new[] { cast.Lead, cast.Engineer, cast.Tester }, Is.EqualTo(new[] { Lead, Engineer, Tester }));
    }

    [Test]
    public void Should_FallBackToTheAdmin_When_NobodyIsOnTheProject()
    {
        var cast = Cast();

        Assert.That(new[] { cast.Lead, cast.Engineer, cast.Tester }, Is.All.EqualTo(Admin));
    }

    [Test]
    public void Should_GiveTheTestersPartToTheEngineer_When_ThereIsNoTester() =>
        Assert.That(Cast(("engineer@a", Engineer)).Tester, Is.EqualTo(Engineer));

    private static DemoCast Cast(params (string Email, Guid Id)[] people) =>
        new(Guid.Empty, Admin, people.ToDictionary(person => person.Email, person => person.Id));
}
