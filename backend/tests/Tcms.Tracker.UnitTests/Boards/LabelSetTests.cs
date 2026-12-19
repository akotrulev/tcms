using Tcms.Tracker.Boards;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;

namespace Tcms.Tracker.UnitTests.Boards;

[TestFixture]
public sealed class LabelSetTests
{
    [Test]
    public void Should_AddAndRemoveOnlyTheDifference_When_TheSetIsReplaced()
    {
        var set = LabelSet.Replace([Second, Third, Third], [First, Second, Third], [First, Second]);

        Assert.Multiple(() =>
        {
            Assert.That(set.Foreign, Is.Zero);
            Assert.That(set.Wanted, Is.EquivalentTo(new[] { Second, Third }));
            Assert.That(set.Add, Is.EquivalentTo(new[] { Third }));
            Assert.That(set.Remove, Is.EquivalentTo(new[] { First }));
        });
    }

    [Test]
    public void Should_TakeEveryLabelOff_When_NoListIsSent()
    {
        var set = LabelSet.Replace(null, [First], [First]);

        Assert.Multiple(() =>
        {
            Assert.That(set.Add, Is.Empty);
            Assert.That(set.Remove, Is.EquivalentTo(new[] { First }));
        });
    }

    [Test]
    public void Should_CountTheStrangers_When_AnIdIsNotTheProjects() =>
        Assert.That(LabelSet.Replace([First, Second, Third], [First], []).Foreign, Is.EqualTo(2));

    [TestCase("BUG", null, true)]
    [TestCase("ui", null, false)]
    public void Should_MatchNamesWithoutRegardToCase_When_ANameIsTaken(string name, Guid? excluding, bool taken) =>
        Assert.That(LabelRules.Taken([(First, "bug")], name, excluding), Is.EqualTo(taken));

    [Test]
    public void Should_LetALabelKeepItsOwnName_When_ItIsRenamed() =>
        Assert.That(LabelRules.Taken([(First, "bug")], "Bug", First), Is.False);
}
