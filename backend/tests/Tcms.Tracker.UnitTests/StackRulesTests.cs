using Tcms.Tracker.Releases;

namespace Tcms.Tracker.UnitTests;

/// <summary>Plan 036 §2: what a stack write refuses, and the sentences it refuses with.</summary>
[TestFixture]
public sealed class StackRulesTests
{
    private static readonly Guid A = new("00000000-0000-7000-8000-00000000000a");
    private static readonly Guid B = new("00000000-0000-7000-8000-00000000000b");
    private static readonly Guid C = new("00000000-0000-7000-8000-00000000000c");

    [TestCase(null, "")]
    [TestCase("  Backend ", "Backend")]
    public void Should_TrimTheName_When_ReadingIt(string? sent, string expected) =>
        Assert.That(StackRules.NameOf(sent), Is.EqualTo(expected));

    [TestCase(1)]
    [TestCase(40)]
    public void Should_AcceptTheName_When_ItIsOneToFortyCharacters(int length) =>
        Assert.That(StackRules.NameRefusal(new string('n', length)), Is.Null);

    [TestCase(0, "A stack needs a name — Backend, Frontend, Mobile.")]
    [TestCase(41, "A stack name is at most 40 characters.")]
    public void Should_RefuseTheNameOnTheNameField_When_ItIsEmptyOrTooLong(int length, string sentence) =>
        Assert.That(StackRules.NameRefusal(new string('n', length)), Is.EqualTo(new Dictionary<string, IReadOnlyList<string>> { ["name"] = [sentence] }));

    [TestCase(null, null)]
    [TestCase("", null)]
    [TestCase("  \n ", null)]
    [TestCase("  Follow the checklist.\n", "Follow the checklist.")]
    public void Should_ReadABlankProcedureAsTheBuiltInOne_When_ReadingIt(string? sent, string? expected) =>
        Assert.That(StackRules.ProcedureOf(sent), Is.EqualTo(expected));

    [TestCase(1)]
    [TestCase(10_000)]
    public void Should_AcceptTheProcedure_When_ItIsAtMostTenThousandCharacters(int length) =>
        Assert.That(StackRules.ProcedureRefusal(new string('p', length)), Is.Null);

    [Test]
    public void Should_RefuseTheProcedureOnItsField_When_ItIsOverTenThousandCharacters() =>
        Assert.That(StackRules.ProcedureRefusal(new string('p', 10_001))?.Keys, Is.EqualTo(new[] { "testProcedure" }));

    [TestCase(null, "1.0.0")]
    [TestCase("", "1.0.0")]
    [TestCase("  ", "1.0.0")]
    [TestCase(" 4.2.0 ", "4.2.0")]
    public void Should_DefaultTheFirstVersion_When_NoneIsSent(string? sent, string expected) =>
        Assert.That(StackRules.FirstVersionOf(sent), Is.EqualTo(expected));

    [Test]
    public void Should_FindTheNameTaken_When_AnotherStackHoldsItInAnyCase() =>
        Assert.That(StackRules.NameTaken([(A, "Backend")], "BACKEND", null), Is.True);

    [Test]
    public void Should_NotFindTheNameTaken_When_OnlyTheStackItselfHoldsIt() =>
        Assert.That(StackRules.NameTaken([(A, "Backend"), (B, "Mobile")], "backend", A), Is.False);

    [Test]
    public void Should_AcceptTheOrder_When_EveryActiveStackIsNamedOnce() =>
        Assert.That(StackRules.IsCompleteOrder([C, A, B], [A, B, C]), Is.True);

    [Test]
    public void Should_RefuseTheOrder_When_AStackIsMissing() =>
        Assert.That(StackRules.IsCompleteOrder([A, B], [A, B, C]), Is.False);

    [Test]
    public void Should_RefuseTheOrder_When_AStackIsRepeated() =>
        Assert.That(StackRules.IsCompleteOrder([A, B, B], [A, B, C]), Is.False);

    [Test]
    public void Should_RefuseTheOrder_When_AnUnknownStackIsNamed() =>
        Assert.That(StackRules.IsCompleteOrder([A, B, new Guid("00000000-0000-7000-8000-0000000000ff")], [A, B, C]), Is.False);

    [TestCase(1, null, "The open release of Backend holds 1 issue. Move them to another release or take them out, then archive.")]
    [TestCase(2, "2.4.0", "The open release of Backend holds 2 issues. Move them to another release or take them out, then archive.")]
    [TestCase(0, "2.4.0", "Release 2.4.0 of Backend is cut and not closed yet. Archive the stack once it is.")]
    public void Should_NameWhatHoldsTheArchive_When_TheStackIsInUse(int issues, string? cut, string expected) =>
        Assert.That(StackRules.InUseDetail("Backend", issues, cut), Is.EqualTo(expected));

    [Test]
    public void Should_AllowTheArchive_When_NothingHoldsIt() =>
        Assert.That(StackRules.InUseDetail("Backend", 0, null), Is.Null);

    [TestCase(false, 0, false, true)]
    [TestCase(false, 1, true, true)]
    [TestCase(false, 1, false, false)]
    [TestCase(false, 2, true, false)]
    [TestCase(true, 0, false, false)]
    [TestCase(true, 1, true, false)]
    public void Should_DeleteOnlyAStackNothingEverCarried_When_ItsReleaseIsAnEmptyOpenOne(
        bool carried, int releases, bool onlyOpenAndEmpty, bool expected) =>
        Assert.That(StackRules.IsDeletable(carried, releases, onlyOpenAndEmpty), Is.EqualTo(expected));

    [Test]
    public void Should_TellTheManagerToArchive_When_TheStackHasAHistory() =>
        Assert.That(StackRules.HistoryDetail("Backend"), Does.Contain("Archive it instead"));

    [Test]
    public void Should_NameTheCount_When_TheOrderIsRefused() =>
        Assert.That(StackRules.OrderRefusal(3), Does.Contain("the project has 3"));
}
