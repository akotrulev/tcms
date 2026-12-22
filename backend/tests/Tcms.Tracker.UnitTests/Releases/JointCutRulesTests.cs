using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>Which releases one cut request names, which unmet needs stop it, and what its refusals say (plan 042 §2).</summary>
[TestFixture]
public sealed class JointCutRulesTests
{
    private static readonly Guid Web = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Api = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid App = new("33333333-3333-3333-3333-333333333333");

    private static readonly NeedPair WebNeedsApi = new("SHP-12", "SHP-7");
    private static readonly NeedPair ApiNeedsApp = new("SHP-7", "SHP-9");

    private static CutBody Body(params CutRefBody?[] also) => new(["SHP-1"], [], null, null, also);

    private static CutRefBody Further(Guid? releaseId) => new(releaseId, [], [], null, null);

    [Test]
    public void Should_ChooseOnlyThePathsRelease_When_NoBodyIsSent()
    {
        var (choices, invalid) = CutRules.ChoicesOf(Web, null);

        Assert.Multiple(() =>
        {
            Assert.That(choices, Is.EqualTo(new[] { new CutChoice(Web, string.Empty, null) }));
            Assert.That(invalid, Is.Null);
        });
    }

    [Test]
    public void Should_ChooseOnlyThePathsRelease_When_AlsoIsAbsent()
    {
        var (choices, _) = CutRules.ChoicesOf(Web, new CutBody(["SHP-1"], [], null, null));

        Assert.That(choices.Select(choice => choice.ReleaseId), Is.EqualTo(new[] { Web }));
    }

    [Test]
    public void Should_KeepTheRequestsOrder_When_AlsoNamesFurtherReleases()
    {
        var (choices, _) = CutRules.ChoicesOf(Web, Body(Further(App), Further(Api)));

        Assert.That(
            choices.Select(choice => (choice.ReleaseId, choice.Field)),
            Is.EqualTo(new[] { (Web, string.Empty), (App, "also[0]."), (Api, "also[1].") }));
    }

    [Test]
    public void Should_GiveAFurtherReleaseItsOwnChoices_When_AlsoNamesIt()
    {
        var date = new DateOnly(2027, 3, 1);

        var (choices, _) = CutRules.ChoicesOf(Web, Body(new CutRefBody(Api, ["SHP-7"], ["SHP-8"], "2.0.0", date)));

        var own = choices[1].Body!;
        Assert.Multiple(() =>
        {
            Assert.That(own.SeenKeys, Is.EqualTo(new[] { "SHP-7" }));
            Assert.That(own.HoldBack, Is.EqualTo(new[] { "SHP-8" }));
            Assert.That(own.NextVersion, Is.EqualTo("2.0.0"));
            Assert.That(own.NextTargetDate, Is.EqualTo(date));
        });
    }

    private static IEnumerable<TestCaseData> UnusableSets()
    {
        yield return new TestCaseData(Body([null]), "also[0].releaseId").SetArgDisplayNames("AnEmptyEntry");
        yield return new TestCaseData(Body(Further(null)), "also[0].releaseId").SetArgDisplayNames("NoRelease");
        yield return new TestCaseData(Body(Further(Web)), "also[0].releaseId").SetArgDisplayNames("ThePathsAgain");
        yield return new TestCaseData(Body(Further(Api), Further(Api)), "also[1].releaseId").SetArgDisplayNames("OneTwice");
    }

    [TestCaseSource(nameof(UnusableSets))]
    public void Should_FileTheEntry_When_ItNamesNoReleaseOrARepeatedOne(object body, string field)
    {
        var (choices, invalid) = CutRules.ChoicesOf(Web, (CutBody)body);

        Assert.Multiple(() =>
        {
            Assert.That(invalid!.Errors.Keys, Is.EqualTo(new[] { field }));
            Assert.That(choices, Is.Empty);
        });
    }

    [Test]
    public void Should_FileTheFieldUnderItsEntry_When_AFurtherReleaseRefusesAField()
    {
        var refused = new CutDecision.Invalid(FieldErrors.One("holdBack", "no"));

        var filed = (CutDecision.Invalid)CutRules.Under("also[1].", refused);

        Assert.That(filed.Errors.Keys, Is.EqualTo(new[] { "also[1].holdBack" }));
    }

    [Test]
    public void Should_LeaveTheRefusal_When_ItFilesNoField() =>
        Assert.That(CutRules.Under("also[1].", new CutDecision.Empty()), Is.EqualTo(new CutDecision.Empty()));

    [Test]
    public void Should_NameEveryUnmetPair_When_NoneIsAcknowledged() =>
        Assert.That(
            CutRules.Unacknowledged([WebNeedsApi, ApiNeedsApp], null), Is.EqualTo(new[] { WebNeedsApi, ApiNeedsApp }));

    [Test]
    public void Should_NameOnlyTheMissingPair_When_TheOtherIsAcknowledged() =>
        Assert.That(
            CutRules.Unacknowledged([WebNeedsApi, ApiNeedsApp], [new NeedPair("SHP-12", "SHP-7")]),
            Is.EqualTo(new[] { ApiNeedsApp }));

    [Test]
    public void Should_NameNothing_When_ExtraAndEmptyEntriesComeWithTheUnmetPair() =>
        Assert.That(
            CutRules.Unacknowledged([WebNeedsApi], [null, ApiNeedsApp, WebNeedsApi]), Is.Empty);

    [Test]
    public void Should_StillNameThePair_When_ItIsAcknowledgedTheOtherWayRound() =>
        Assert.That(
            CutRules.Unacknowledged([WebNeedsApi], [new NeedPair("SHP-7", "SHP-12")]), Is.EqualTo(new[] { WebNeedsApi }));

    [Test]
    public void Should_Answer409NamingEveryPair_When_NeedsAreUnmet()
    {
        var refused = new CutOutcome.Refused(new CutDecision.NeedsUnmet([WebNeedsApi, ApiNeedsApp]), null);

        var answer = (ProblemResult)ReleaseCutEndpoints.Answer(new TrackerGate<CutOutcome>.Allowed(refused));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Problem.Status, Is.EqualTo(409));
            Assert.That(answer.Problem.Type, Does.EndWith("release-needs-unmet"));
            Assert.That(answer.Problem.Detail, Does.Contain("SHP-12 needs SHP-7, SHP-7 needs SHP-9"));
        });
    }

    [Test]
    public void Should_OpenTheDetailWithTheRelease_When_OneReleaseRefuses()
    {
        var refused = new CutOutcome.Refused(new CutDecision.Changed(), "Backend 2.5.0");

        var answer = (ProblemResult)ReleaseCutEndpoints.Answer(new TrackerGate<CutOutcome>.Allowed(refused));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Problem.Detail, Does.StartWith("Backend 2.5.0: "));
            Assert.That(answer.Problem.Type, Does.EndWith("release-changed"));
            Assert.That(answer.Problem.Status, Is.EqualTo(409));
        });
    }
}
