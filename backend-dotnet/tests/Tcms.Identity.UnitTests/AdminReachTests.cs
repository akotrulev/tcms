namespace Tcms.Identity.UnitTests;

/// <summary>The one place the grant gate is decided: a project grant by the project, a company grant by company-wide reach.</summary>
[TestFixture]
public sealed class AdminReachTests
{
    private static readonly Guid Staffed = Guid.Parse("01938a00-0000-7000-8000-000000000001");
    private static readonly Guid Seen = Guid.Parse("01938a00-0000-7000-8000-000000000002");
    private static readonly Guid Elsewhere = Guid.Parse("01938a00-0000-7000-8000-000000000003");

    private static AdminReach Reach(bool companyWide) =>
        new([Staffed, Seen], [Staffed], companyWide, false, false, false, true);

    [TestCase(true)]
    [TestCase(false)]
    public void Should_StaffAProjectByItsGrantAlone_When_TheGrantNamesOne(bool companyWide)
    {
        Assert.Multiple(() =>
        {
            Assert.That(Reach(companyWide).MayStaff(Staffed), Is.True);
            Assert.That(Reach(companyWide).MayStaff(Seen), Is.False);
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Should_StaffTheCompanyOnlyCompanyWide_When_TheGrantNamesNoProject(bool companyWide)
    {
        Assert.That(Reach(companyWide).MayStaff(null), Is.EqualTo(companyWide));
    }

    [Test]
    public void Should_SeeOnlyVisibleProjects_When_AskedAboutOne()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Reach(true).MaySee(Seen), Is.True);
            Assert.That(Reach(true).MaySee(Elsewhere), Is.False);
            Assert.That(Reach(true).MaySee(null), Is.False);
        });
    }
}
