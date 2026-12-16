using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Tenancy;

/// <summary>
/// Display keys: one counter per company and entity type, read from its <c>key_sequence</c> row; a range is
/// consecutive and the next caller starts after it; no number is issued twice; a company with no counter fails
/// loudly, naming the repair.
/// Ported from <c>backend/src/test/java/com/tcms/tenancy/DisplayKeyAllocationTest.java</c>.
/// </summary>
/// <remarks>
/// Red until B5 replaces B3's <c>IDisplayKeys</c> stub: every failure here is <c>NotImplementedException("B5")</c>.
/// The Java exceptions take their .NET types: <c>IllegalStateException</c> → <see cref="InvalidOperationException"/>,
/// <c>IllegalArgumentException</c> → <see cref="ArgumentException"/>, a missing company →
/// <see cref="CompanyContextMissingException"/> (plan 025 §5).
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class DisplayKeyAllocationTests : DotnetOnlyTest
{
    private Guid seeded;
    private Guid alsoSeeded;
    private Guid unseeded;

    private DisplayKeyFlow Keys => new(App);

    [SetUp]
    public async Task SeedTwoProvisionedCompaniesAndOneWithoutCounters()
    {
        seeded = await Seed.CompanyAsync(Cancellation);
        alsoSeeded = await Seed.CompanyAsync(Cancellation);
        unseeded = await Seed.CompanyAsync(Cancellation);
        await Seed.CompanyDefaultsAsync(seeded, Cancellation);
        await Seed.CompanyDefaultsAsync(alsoSeeded, Cancellation);
    }

    [Test]
    public async Task Should_AllocateTC1ThenTC2_When_ACompanyTakesItsFirstCaseKeys()
    {
        var first = await Keys.AllocateAsync(seeded, DisplayKeyEntityType.Case, 1, Cancellation);
        var second = await Keys.AllocateAsync(seeded, DisplayKeyEntityType.Case, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.KeyAt(0), Is.EqualTo("TC-1"));
            Assert.That(second.KeyAt(0), Is.EqualTo("TC-2"));
        });
    }

    [TestCase(DisplayKeyEntityType.Case, "TC-1")]
    [TestCase(DisplayKeyEntityType.Suite, "TS-1")]
    [TestCase(DisplayKeyEntityType.Plan, "TP-1")]
    [TestCase(DisplayKeyEntityType.Run, "TR-1")]
    [TestCase(DisplayKeyEntityType.DocPage, "DOC-1")]
    public async Task Should_TakeThePrefixFromTheRow_When_AnEntityTypeTakesItsFirstKey(DisplayKeyEntityType type, string expected)
    {
        var allocation = await Keys.AllocateAsync(seeded, type, 1, Cancellation);

        Assert.That(allocation.KeyAt(0), Is.EqualTo(expected), "TC-/TS-/TP-/TR-/DOC- are data seeded by V5, not constants in code");
    }

    [Test]
    public async Task Should_LeaveTheCaseCounterAlone_When_ASuiteKeyIsTaken()
    {
        await Keys.AllocateAsync(seeded, DisplayKeyEntityType.Suite, 1, Cancellation);

        var caseKey = await Keys.AllocateAsync(seeded, DisplayKeyEntityType.Case, 1, Cancellation);

        Assert.That(caseKey.KeyAt(0), Is.EqualTo("TC-1"), "each entity type has its own counter");
    }

    [Test]
    public async Task Should_ReserveThreeConsecutiveKeys_When_ARangeOfThreeIsAsked()
    {
        var block = await Keys.AllocateAsync(seeded, DisplayKeyEntityType.Case, 3, Cancellation);
        var next = await Keys.AllocateAsync(seeded, DisplayKeyEntityType.Case, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(block.Count, Is.EqualTo(3));
            Assert.That(new[] { block.KeyAt(0), block.KeyAt(1), block.KeyAt(2) }, Is.EqualTo(new[] { "TC-1", "TC-2", "TC-3" }));
            Assert.That(next.KeyAt(0), Is.EqualTo("TC-4"), "the next caller starts after the reserved range");
        });
    }

    [Test]
    public async Task Should_HandBackTheNumericPart_When_ARangeIsReserved()
    {
        var block = await Keys.AllocateAsync(seeded, DisplayKeyEntityType.Case, 2, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(block.SeqAt(0), Is.EqualTo(1L), "key_seq is what sorts: TC-10000 sorts before TC-9999 as text");
            Assert.That(block.KeyAt(0), Is.EqualTo("TC-1"));
            Assert.That(block.SeqAt(1), Is.EqualTo(2L));
        });
    }

    [Test]
    public async Task Should_NeverIssueANumberTwice_When_TwentyFiveRangesAreTaken()
    {
        var blocks = await Keys.AllocateRepeatedlyAsync(seeded, DisplayKeyEntityType.Case, 2, 25, Cancellation);

        var issued = blocks.SelectMany(block => new[] { block.SeqAt(0), block.SeqAt(1) }).ToList();

        Assert.That(issued, Is.Unique.And.Count.EqualTo(50), "the property MAX(key_seq) + 1 does not have");
    }

    [Test]
    public async Task Should_NumberEachCompanyFromOne_When_TwoCompaniesTakeKeys()
    {
        await Keys.AllocateAsync(seeded, DisplayKeyEntityType.Case, 1, Cancellation);
        await Keys.AllocateAsync(seeded, DisplayKeyEntityType.Case, 1, Cancellation);

        var other = await Keys.AllocateAsync(alsoSeeded, DisplayKeyEntityType.Case, 1, Cancellation);

        Assert.That(other.KeyAt(0), Is.EqualTo("TC-1"), "not TC-3: a shared counter leaks how many cases another client wrote");
    }

    [Test]
    public void Should_FailNamingProvisionCompany_When_TheCompanyHasNoCounter()
    {
        var refusal = Assert.ThrowsAsync<InvalidOperationException>(() => Keys.AllocateAsync(unseeded, DisplayKeyEntityType.Case, 1, Cancellation));

        Assert.That(refusal.Message, Does.Contain("provision-company").And.Contain("CASE"), "UPDATE … RETURNING matching nothing is an empty result; a null key fails three layers from the cause");
    }

    [Test]
    public void Should_Refuse_When_NoCompanyIsSet()
    {
        Assert.ThrowsAsync<CompanyContextMissingException>(() => Keys.AllocateWithNoCompanyAsync(DisplayKeyEntityType.Case, 1, Cancellation), "the company comes from the scope, never from an argument a call site can get wrong");
    }

    [Test]
    public void Should_Refuse_When_TheCountIsNotPositive()
    {
        Assert.CatchAsync<ArgumentException>(() => Keys.AllocateAsync(seeded, DisplayKeyEntityType.Case, 0, Cancellation), "zero keys is a programming error, not an empty allocation");
    }

    [Test]
    public async Task Should_RefuseAnIndex_When_ItIsOutsideTheReservedBlock()
    {
        var block = await Keys.AllocateAsync(seeded, DisplayKeyEntityType.Case, 2, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(() => block.KeyAt(2), Throws.TypeOf<ArgumentOutOfRangeException>(), "a number the counter did not reserve");
            Assert.That(() => block.SeqAt(-1), Throws.TypeOf<ArgumentOutOfRangeException>());
        });
    }

    [Test]
    public async Task Should_PointTheRowAtTheFirstUnreservedNumber_When_FiveAreTaken()
    {
        await Keys.AllocateAsync(seeded, DisplayKeyEntityType.Case, 5, Cancellation);

        var next = await new KeySequenceProbe(Connections).NextValueAsync(seeded, "CASE", Cancellation);

        Assert.That(next, Is.EqualTo(6L), $"company {seeded}: what the row says is what was handed out");
    }
}
