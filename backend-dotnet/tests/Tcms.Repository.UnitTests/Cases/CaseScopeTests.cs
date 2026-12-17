using Tcms.Repository.Cases;

namespace Tcms.Repository.UnitTests.Cases;

[TestFixture]
public sealed class CaseScopeTests
{
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-00000000c001");
    private static readonly Guid Suite = Guid.Parse("0193f000-0000-7000-8000-00000000e001");

    [Test]
    public void Should_Refuse_When_ThereAreNoProjects()
    {
        Assert.Throws<ArgumentException>(() => new CaseScope([], null, [], true, true, null, null, null));
    }

    [Test]
    public void Should_Refuse_When_ASuiteIsNamedWithoutTheTreeBound()
    {
        Assert.Throws<ArgumentException>(() => new CaseScope([Project], null, [Suite], true, false, null, null, null));
    }

    [Test]
    public void Should_Refuse_When_AResolvedMembershipIsNamedWithoutTheTreeBound()
    {
        Assert.Throws<ArgumentException>(() => new CaseScope([Project], [Suite], [], true, false, null, null, null));
    }

    [Test]
    public void Should_BeUnboundedByTree_When_ItSpansProjects()
    {
        var scope = CaseScope.AcrossProjects([Project]);

        Assert.Multiple(() =>
        {
            Assert.That(scope.BoundByTree, Is.False);
            Assert.That(scope.IncludeUnfiled, Is.True);
            Assert.That(scope.LiveSuiteIds, Is.Empty);
            Assert.That(scope.MemberCaseIds, Is.Null);
        });
    }

    [Test]
    public void Should_KeepNullAndEmptyApart_When_AClassificationFilterIsGiven()
    {
        var scope = new CaseScope([Project], null, [Suite], false, true, [], null, null);

        Assert.Multiple(() =>
        {
            Assert.That(scope.FeatureIds, Is.Empty);
            Assert.That(scope.TestTypeIds, Is.Null);
        });
    }
}
