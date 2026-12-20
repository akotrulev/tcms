using Tcms.Execution.Ingestion;
using Tcms.Http.Contract;
using Tcms.Execution.UnitTests.Runs;

namespace Tcms.Execution.UnitTests.Ingestion;

[TestFixture]
public sealed class MatchLadderTests
{
    private static IngestedResult Result(string name) => new(null, name, IngestedOutcome.PASSED, null, null);

    [TestCase("shouldRefund[TC-1042]", new[] { "TC-1042" })]
    [TestCase("X-TC-1042", new[] { "TC-1042" })]
    [TestCase("TC-1 and TC-2 and TC-1", new[] { "TC-1", "TC-2" })]
    [TestCase("aTC-1042", new string[0])]
    [TestCase("ABCDEFGHIJK-1", new string[0])]
    [TestCase("éTC-1", new[] { "TC-1" })]
    public void Should_FindWordBoundedKeys_When_ANameEmbedsThem(string name, string[] expected) =>
        Assert.That(MatchLadder.DisplayKeysIn(name), Is.EqualTo(expected));

    [Test]
    public void Should_MatchTheCase_When_EveryKeyInTheNameIsItsOwn()
    {
        var byKey = new Dictionary<string, Guid> { ["TC-1"] = TestIds.Of(1), ["TC-2"] = TestIds.Of(1) };

        Assert.That(MatchLadder.SoleCase("TC-1 TC-2 TC-9", byKey), Is.EqualTo(TestIds.Of(1)));
    }

    [TestCase("TC-1 TC-2")]
    [TestCase("TC-9")]
    public void Should_MatchNothing_When_TheNameNamesSeveralCasesOrNone(string name)
    {
        var byKey = new Dictionary<string, Guid> { ["TC-1"] = TestIds.Of(1), ["TC-2"] = TestIds.Of(2) };

        Assert.That(MatchLadder.SoleCase(name, byKey), Is.Null);
    }

    [Test]
    public void Should_KeepTheEarlierRungsAnswerAndTheOrder_When_ALaterRungResolves()
    {
        var first = MatchLadder.Resolve(
            MatchLadder.Unmatched([Result("a"), Result("b"), Result("c")]),
            MatchKinds.AutomationKey,
            result => result.Name == "a" ? TestIds.Of(1) : null);

        var second = MatchLadder.Resolve(first, MatchKinds.DisplayKey, result => result.Name == "c" ? null : TestIds.Of(2));

        Assert.That(
            second.Select(match => (match.Result.Name, match.Kind, match.CaseId)),
            Is.EqualTo(new (string, string, Guid?)[]
            {
                ("a", MatchKinds.AutomationKey, TestIds.Of(1)),
                ("b", MatchKinds.DisplayKey, TestIds.Of(2)),
                ("c", MatchKinds.Unmatched, null),
            }));
    }

    [Test]
    public void Should_LookUpEachOpenNameOnce_When_SomeAreAnsweredAndSomeBlank()
    {
        var matches = MatchLadder.Resolve(
            MatchLadder.Unmatched([Result("done"), Result("open"), Result("open"), Result(" ")]),
            MatchKinds.AutomationKey,
            result => result.Name == "done" ? TestIds.Of(1) : null);

        Assert.That(MatchLadder.NamesStillOpen(matches, result => result.FullName), Is.EqualTo(new[] { "open" }));
    }
}
