using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>What a cut refuses, in order; where each issue goes; and the part an issue reads as.</summary>
[TestFixture]
public sealed class CutRulesTests
{
    private static readonly string[] Counted = ["SHP-1", "SHP-2"];
    private static readonly string[] Versions = ["2.3.0", "2.4.0"];
    private static readonly Guid Story = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Task = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Area = new("33333333-3333-3333-3333-333333333333");

    private static CutBody Body(string[]? seen = null, string[]? holdBack = null, string? nextVersion = null) =>
        new(seen ?? Counted, holdBack ?? [], nextVersion, null);

    private static CutDecision Decide(CutBody? body, ReleaseStatus status = ReleaseStatus.OPEN, string[]? counted = null) =>
        CutRules.Decide(status, "2.4.0", counted ?? Counted, Versions, body);

    private static IEnumerable<string> FieldsOf(CutDecision decision) => ((CutDecision.Invalid)decision).Errors.Keys;

    [Test]
    public void Should_ProposeTheNextVersion_When_NoneIsSent()
    {
        var decision = Decide(Body());

        Assert.That(((CutDecision.Proceed)decision).NextVersion, Is.EqualTo("2.5.0"));
    }

    [Test]
    public void Should_HoldTheNamedKeys_When_SomeStayBehind()
    {
        var decision = Decide(Body(holdBack: ["SHP-2"]));

        Assert.That(((CutDecision.Proceed)decision).Held, Is.EquivalentTo(new[] { "SHP-2" }));
    }

    [Test]
    public void Should_FileSeenKeys_When_NoBodyIsSent() => Assert.That(FieldsOf(Decide(null)), Is.EqualTo(new[] { "seenKeys" }));

    [Test]
    public void Should_FileHoldBack_When_TheListIsAbsent() =>
        Assert.That(FieldsOf(Decide(new CutBody(Counted, null, null, null))), Is.EqualTo(new[] { "holdBack" }));

    [TestCase(ReleaseStatus.CUT)]
    [TestCase(ReleaseStatus.CLOSED)]
    public void Should_SayItIsNotOpen_When_ItWasCutOrClosed(ReleaseStatus status) =>
        Assert.That(Decide(Body(seen: ["SHP-9"]), status), Is.EqualTo(new CutDecision.NotOpen()));

    [Test]
    public void Should_Proceed_When_TheSameKeysAreSeenInAnotherOrderAndTwice() =>
        Assert.That(Decide(Body(seen: ["SHP-2", "SHP-1", "SHP-2"])), Is.InstanceOf<CutDecision.Proceed>());

    [TestCase("SHP-1")]
    [TestCase("SHP-1", "SHP-2", "SHP-3")]
    [TestCase("shp-1", "shp-2")]
    public void Should_SayTheReleaseChanged_When_TheSeenKeysAreAnotherSet(params string[] seen) =>
        Assert.That(Decide(Body(seen: seen)), Is.EqualTo(new CutDecision.Changed()));

    [Test]
    public void Should_FileHoldBack_When_AHeldKeyWasNotShown() =>
        Assert.That(FieldsOf(Decide(Body(holdBack: ["SHP-9"]))), Is.EqualTo(new[] { "holdBack" }));

    [Test]
    public void Should_SayThereIsNothingToCut_When_EverythingIsHeld() =>
        Assert.That(Decide(Body(holdBack: ["SHP-1", "SHP-2"])), Is.EqualTo(new CutDecision.Empty()));

    [Test]
    public void Should_SayThereIsNothingToCut_When_TheReleaseHoldsNothing() =>
        Assert.That(Decide(Body(seen: []), counted: []), Is.EqualTo(new CutDecision.Empty()));

    [TestCase("2.4.0")]
    [TestCase(" 2.3.0 ")]
    public void Should_SayTheVersionIsTaken_When_TheStackHoldsIt(string sent) =>
        Assert.That(Decide(Body(nextVersion: sent)), Is.EqualTo(new CutDecision.VersionTaken(sent.Trim())));

    [Test]
    public void Should_TakeTheVersion_When_ItIsFortyCharacters()
    {
        var decision = Decide(Body(nextVersion: new string('9', 40)));

        Assert.That(((CutDecision.Proceed)decision).NextVersion, Has.Length.EqualTo(40));
    }

    [TestCase(41)]
    [TestCase(0)]
    public void Should_FileNextVersion_When_ItIsBlankOrTooLong(int length) =>
        Assert.That(FieldsOf(Decide(Body(nextVersion: new string('9', length)))), Is.EqualTo(new[] { "nextVersion" }));

    [Test]
    public void Should_MoveOn_When_TheIssueOnlyTargetsTheRelease() =>
        Assert.That(CutRules.MoveOf(Task, Story, false, new HashSet<Guid> { Story }), Is.EqualTo(CutMove.MovesOn));

    [Test]
    public void Should_HoldTheIssue_When_ItIsNamed() =>
        Assert.That(CutRules.MoveOf(Story, null, true, new HashSet<Guid> { Story }), Is.EqualTo(CutMove.HeldBack));

    [Test]
    public void Should_HoldTheTask_When_ItsStoryIsNamed() =>
        Assert.That(CutRules.MoveOf(Task, Story, true, new HashSet<Guid> { Story }), Is.EqualTo(CutMove.HeldBack));

    [Test]
    public void Should_Stay_When_NeitherItNorItsParentIsHeld() =>
        Assert.That(CutRules.MoveOf(Task, Story, true, new HashSet<Guid>()), Is.EqualTo(CutMove.Stays));

    [Test]
    public void Should_Stay_When_ItHasNoParentAndIsNotHeld() =>
        Assert.That(CutRules.MoveOf(Story, null, true, new HashSet<Guid> { Task }), Is.EqualTo(CutMove.Stays));

    [Test]
    public void Should_ReadTheGivenPart_When_TheAreaIsTheSameAndThePartExists() =>
        Assert.That(CutRules.PartOf(2, Area, Area, [1, 2]), Is.EqualTo(2));

    [Test]
    public void Should_ReadTheGivenPart_When_NoAreaEqualsNoArea() =>
        Assert.That(CutRules.PartOf(2, null, null, [1, 2]), Is.EqualTo(2));

    [TestCase(null)]
    [TestCase(5)]
    public void Should_ReadTheLowestPart_When_NoPartWasGivenOrItIsGone(int? given) =>
        Assert.That(CutRules.PartOf(given, Area, Area, [3, 2]), Is.EqualTo(2));

    [Test]
    public void Should_ReadTheLowestPart_When_TheAreaWasCorrected() =>
        Assert.That(CutRules.PartOf(3, null, Area, [2, 3]), Is.EqualTo(2));

    [Test]
    public void Should_ReadPartOne_When_TheAreaHasNoPart() => Assert.That(CutRules.PartOf(2, Area, Area, []), Is.EqualTo(1));
}
