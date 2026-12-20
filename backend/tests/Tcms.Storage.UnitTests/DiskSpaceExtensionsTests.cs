namespace Tcms.Storage.UnitTests;

/// <summary>Plan 035 TP-030 and TP-033: the floor and the warning at their boundaries, on a disk of 1,000 bytes.</summary>
[TestFixture]
public sealed class DiskSpaceExtensionsTests
{
    private static FakeDisk Disk(long free) => new(1_000, () => free);

    [TestCase(149, true)]
    [TestCase(150, true)]
    [TestCase(151, false)]
    public void Should_AdmitTheWrite_When_AtLeastTheFloorStaysFree(long incoming, bool admitted)
    {
        Assert.That(Disk(200).Admits(incoming, 5), Is.EqualTo(admitted));
    }

    [TestCase(49, false)]
    [TestCase(50, true)]
    public void Should_HoldTheFloorOnWhatIsFreeNow_When_NothingMoreIsComing(long free, bool admitted)
    {
        Assert.That(Disk(free).Admits(0, 5), Is.EqualTo(admitted));
    }

    [TestCase(0, true)]
    [TestCase(100, false)]
    public void Should_AnswerForTheWholeRangeOfTheSetting_When_HalfTheDiskIsFree(int minFreePercent, bool admitted)
    {
        Assert.That(Disk(500).Admits(1, minFreePercent), Is.EqualTo(admitted));
    }

    [Test]
    public void Should_RefuseRatherThanOverflow_When_TheDeclaredLengthIsTheLargestThereIs()
    {
        Assert.That(Disk(1_000).Admits(long.MaxValue, 5), Is.False);
    }

    [TestCase(99, true)]
    [TestCase(100, false)]
    [TestCase(101, false)]
    public void Should_Warn_When_LessThanTheWarningShareIsFree(long free, bool low)
    {
        Assert.That(Disk(free).IsBelow(10), Is.EqualTo(low));
    }
}
