using Tcms.Repository.Cases;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary><c>java.util.UUID</c> compares its halves as signed longs, so a UUID with the top bit set sorts BEFORE one without: not <see cref="Guid"/>'s order, and not the text order.</summary>
[TestFixture]
public sealed class JavaUuidOrderTests
{
    private static readonly Guid TopBitClear = Guid.Parse("7fffffff-ffff-ffff-ffff-ffffffffffff");
    private static readonly Guid TopBitSet = Guid.Parse("80000000-0000-0000-0000-000000000000");
    private static readonly Guid Small = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid SmallHighLow = Guid.Parse("00000000-0000-0000-8000-000000000000");

    [Test]
    public void Should_SortANegativeHighHalfFirst_When_TheTopBitIsSet() =>
        Assert.That(new[] { TopBitClear, Small, TopBitSet }.Order(JavaUuidOrder.Instance), Is.EqualTo(new[] { TopBitSet, Small, TopBitClear }));

    [Test]
    public void Should_SortTheLowHalfSignedToo_When_TheHighHalvesAreEqual() =>
        Assert.That(JavaUuidOrder.Instance.Compare(SmallHighLow, Small), Is.LessThan(0));

    [Test]
    public void Should_AnswerZero_When_TheValuesAreEqual() =>
        Assert.That(JavaUuidOrder.Instance.Compare(Small, Small), Is.Zero);
}
