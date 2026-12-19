using Tcms.Repository.Suites;

namespace Tcms.Repository.UnitTests.Suites;

/// <summary>
/// The composition snapshot and the digest that decides whether a membership is a new version. The expected strings are the
/// bytes the Java wrote (<c>{"caseIds":[…]}</c>, SHA-256 hex), so a suite versioned by either backend compares equal.
/// </summary>
[TestFixture]
public sealed class SuiteCompositionTests
{
    private static readonly Guid CaseA = Guid.Parse("0193f000-0000-7000-8000-00000000c001");
    private static readonly Guid CaseB = Guid.Parse("0193f000-0000-7000-8000-00000000c002");

    [Test]
    public void Should_SerializeCompactWithTheJavaMemberName_When_ASuiteIsEmpty() =>
        Assert.That(new SuiteComposition([]).Serialize(), Is.EqualTo("{\"caseIds\":[]}"));

    [Test]
    public void Should_KeepTheOrderTheMembershipImposed_When_CasesAreListed() =>
        Assert.That(
            new SuiteComposition([CaseA, CaseB]).Serialize(),
            Is.EqualTo("{\"caseIds\":[\"0193f000-0000-7000-8000-00000000c001\",\"0193f000-0000-7000-8000-00000000c002\"]}"));

    [Test]
    public void Should_HashTheSnapshotBytes_When_ACompositionIsDigested() =>
        Assert.Multiple(() =>
        {
            Assert.That(new SuiteComposition([]).Hash(), Is.EqualTo("34e1c76193a82ffec2846355485556f7992d8f8758f2dbad0d46118811e31475"));
            Assert.That(new SuiteComposition([CaseA, CaseB]).Hash(), Is.EqualTo("598c5b27e41a39cc4f530eaf2297fbf045a122a9c70502d5a5ade73fbeb6eb0a"));
        });

    [Test]
    public void Should_WriteNothing_When_TheNewestVersionHoldsTheSameComposition()
    {
        var composition = new SuiteComposition([CaseA]);

        var decision = composition.Decide(composition.Hash(), currentVersionNo: 3);

        Assert.Multiple(() =>
        {
            Assert.That(decision.IsNew, Is.False);
            Assert.That(decision.VersionNo, Is.EqualTo(3));
        });
    }

    [Test]
    public void Should_TakeTheNextNumber_When_TheCompositionDiffersFromTheNewest()
    {
        var composition = new SuiteComposition([CaseA]);

        var decision = composition.Decide(new SuiteComposition([]).Hash(), currentVersionNo: 3);

        Assert.Multiple(() =>
        {
            Assert.That(decision.IsNew, Is.True);
            Assert.That(decision.VersionNo, Is.EqualTo(4));
            Assert.That(decision.ContentHash, Is.EqualTo(composition.Hash()));
        });
    }

    [Test]
    public void Should_BecomeVersionTwoAndLeaveTheFirstAbsent_When_NoVersionIsStored()
    {
        var decision = new SuiteComposition([]).Decide(newestHash: null, currentVersionNo: 1);

        Assert.Multiple(() =>
        {
            Assert.That(decision.IsNew, Is.True);
            Assert.That(decision.VersionNo, Is.EqualTo(2));
        });
    }
}
