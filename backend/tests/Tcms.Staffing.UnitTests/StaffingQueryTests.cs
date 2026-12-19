namespace Tcms.Staffing.UnitTests;

[TestFixture]
public sealed class StaffingQueryTests
{
    private const string First = "0190a000-0000-7000-8000-000000000001";
    private const string Second = "0190a000-0000-7000-8000-000000000002";

    [TestCase(null)]
    [TestCase("")]
    public void Should_ReadNoDate_When_TheParameterIsAbsentOrEmpty(string? value)
    {
        var read = StaffingQuery.TryDate(value, out var date);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.True);
            Assert.That(date, Is.Null);
        });
    }

    [Test]
    public void Should_ReadTheDay_When_TheDateIsIso()
    {
        StaffingQuery.TryDate("2026-09-07", out var date);

        Assert.That(date, Is.EqualTo(new DateOnly(2026, 9, 7)));
    }

    [Test]
    public void Should_Refuse_When_TheDateIsNotIso() => Assert.That(StaffingQuery.TryDate("07/09/2026", out _), Is.False);

    [Test]
    public void Should_ReadNoId_When_TheParameterIsAbsent()
    {
        StaffingQuery.TryIds(null, out var ids);

        Assert.That(ids, Is.Empty);
    }

    [Test]
    public void Should_SplitOnCommas_When_OneValueNamesTwoIds()
    {
        StaffingQuery.TryIds([$"{First}, {Second}"], out var ids);

        Assert.That(ids, Is.EqualTo(new[] { Guid.Parse(First), Guid.Parse(Second) }));
    }

    [Test]
    public void Should_ReadEveryValue_When_TheParameterIsRepeated()
    {
        StaffingQuery.TryIds([First, Second], out var ids);

        Assert.That(ids, Has.Count.EqualTo(2));
    }

    [Test]
    public void Should_Refuse_When_AValueIsNotAnId() => Assert.That(StaffingQuery.TryIds([First, "java"], out _), Is.False);
}
