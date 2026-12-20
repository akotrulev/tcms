using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Storage;

namespace Tcms.Identity.UnitTests;

/// <summary>Plan 035: the order and the totals of the two storage reads, and the low-space flag.</summary>
[TestFixture]
public sealed class StorageUsageViewsTests
{
    private static readonly Guid First = Guid.Parse("0193f000-0000-7000-8000-000000000001");
    private static readonly Guid Second = Guid.Parse("0193f000-0000-7000-8000-000000000002");
    private static readonly Guid Third = Guid.Parse("0193f000-0000-7000-8000-000000000003");

    private static CompanyStorage ThreeProjects() => StorageUsageViews.Company(
        [new ProjectBytes(Second, 700), new ProjectBytes(Third, 700), new ProjectBytes(First, 5_000)],
        new Dictionary<Guid, string> { [First] = "Operations", [Second] = "beta", [Third] = "Alpha" });

    [Test]
    public void Should_ListProjectsLargestFirstThenByName_When_TheyAreServed()
    {
        var served = ThreeProjects().Projects.Select(project => project.ProjectId);

        Assert.That(served, Is.EqualTo(new[] { First, Third, Second }));
    }

    [Test]
    public void Should_BreakATieByTheId_When_TwoProjectsWeighAndAreNamedAlike()
    {
        var served = StorageUsageViews.Company(
            [new ProjectBytes(Second, 700), new ProjectBytes(First, 700)],
            new Dictionary<Guid, string> { [First] = "Media", [Second] = "media" });

        Assert.That(served.Projects.Select(project => project.ProjectId), Is.EqualTo(new[] { First, Second }));
    }

    [Test]
    public void Should_SumEveryProject_When_TheCompanysTotalIsServed()
    {
        Assert.That(ThreeProjects().TotalBytes, Is.EqualTo(6_400));
    }

    [Test]
    public void Should_ServeZeroAndNoProjects_When_TheCompanyHasNoFiles()
    {
        var served = StorageUsageViews.Company([], new Dictionary<Guid, string>());

        Assert.Multiple(() =>
        {
            Assert.That(served.TotalBytes, Is.Zero);
            Assert.That(served.Projects, Is.Empty);
        });
    }

    [Test]
    public void Should_ListCompaniesLargestFirstThenByName_When_TheInstanceIsServed()
    {
        var served = StorageUsageViews.Instance(
            [new Companies(0, Third, "Umbra"), new Companies(900, Second, "Teal"), new Companies(0, First, "Acme")], Disk(500), 10);

        Assert.That(served.Companies.Select(company => company.Name), Is.EqualTo(new[] { "Teal", "Acme", "Umbra" }));
    }

    [TestCase(99, true)]
    [TestCase(100, false)]
    public void Should_FlagLowSpaceAgainstTheDisksNumbers_When_TheInstanceIsServed(long free, bool lowSpace)
    {
        var served = StorageUsageViews.Instance([], Disk(free), 10);

        Assert.That((served.DiskTotalBytes, served.DiskFreeBytes, served.LowSpace), Is.EqualTo((1_000L, free, lowSpace)));
    }

    private static IDiskSpace Disk(long free)
    {
        var disk = Substitute.For<IDiskSpace>();
        disk.FreeBytes.Returns(free);
        disk.TotalBytes.Returns(1_000);
        return disk;
    }
}
