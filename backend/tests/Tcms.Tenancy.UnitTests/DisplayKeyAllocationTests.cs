namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class DisplayKeyAllocationTests
{
    private static readonly DisplayKeyAllocation FromSeven = new("TC-", 7, 3);

    [TestCase(0, 7L)]
    [TestCase(2, 9L)]
    public void Should_CountFromTheFirstValue_When_ReadingASeq(int index, long seq)
    {
        Assert.That(FromSeven.SeqAt(index), Is.EqualTo(seq));
    }

    [TestCase(-1)]
    [TestCase(3)]
    public void Should_Refuse_When_TheIndexIsOutsideTheBlock(int index)
    {
        Assert.That(() => FromSeven.SeqAt(index), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Should_SpellTheKeyUnpadded_When_ReadingAKey()
    {
        Assert.That(new DisplayKeyAllocation("TC-", 1, 1).KeyAt(0), Is.EqualTo("TC-1"));
    }
}
