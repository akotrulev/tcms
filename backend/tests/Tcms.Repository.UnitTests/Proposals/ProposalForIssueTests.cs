using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Proposals;
using static Tcms.Repository.UnitTests.Cases.CaseEditFixtures;

namespace Tcms.Repository.UnitTests.Proposals;

/// <summary>What filing a proposal for an issue judges before it writes (plan 047): the reason, the repeated title, the cap and the area.</summary>
[TestFixture]
public sealed class ProposalForIssueTests
{
    private static readonly Guid AreaDimension = Guid.Parse("0193f000-0000-7000-8000-00000000f601");
    private static readonly Guid TypeDimension = Guid.Parse("0193f000-0000-7000-8000-00000000f602");
    private static readonly Guid Payments = Guid.Parse("0193f000-0000-7000-8000-00000000f603");
    private static readonly Guid Exports = Guid.Parse("0193f000-0000-7000-8000-00000000f604");
    private static readonly Guid Regression = Guid.Parse("0193f000-0000-7000-8000-00000000f605");

    private static ClassificationVocabulary Vocabulary() =>
        ClassificationVocabulary.Of(
        [
            Dimension(AreaDimension, "area", Payments, Exports),
            Dimension(TypeDimension, "test_type", Regression),
        ]);

    private static ClassificationDimension Dimension(Guid id, string key, params Guid[] values) =>
        new(
            ClassificationDimensionAppliesTo.BOTH, ClassificationDimensionCardinality.MULTI, false, id, key, false, key,
            [.. values.Select(value => new ClassificationValue(null, value, "value", null, "value"))]);

    private static AiProposalBody WithReason(string reason) =>
        new(Request() with { Title = "T" }, null, null, null, null, reason);

    private static ProposalStanding[] Waiting(int count) =>
        [.. Enumerable.Range(1, count).Select(number => new ProposalStanding($"Behaviour {number}", "PENDING"))];

    [TestCase(1)]
    [TestCase(500)]
    public void Should_AcceptAReason_When_ItIsWithinTheLimit(int length) =>
        Assert.That(ProposalFiling.Validate(WithReason(new string('r', length))), Is.Empty);

    [Test]
    public void Should_MeasureTheReasonTrimmed_When_ItIsPadded() =>
        Assert.That(ProposalFiling.Validate(WithReason("  " + new string('r', 500) + "  ")), Is.Empty);

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("why\0not")]
    public void Should_RefuseTheReason_When_ItIsBlankOrCannotBeStored(string reason) =>
        Assert.That(ProposalFiling.Validate(WithReason(reason)).Keys, Is.EqualTo(new[] { "reason" }));

    [Test]
    public void Should_RefuseTheReason_When_ItIsOverTheLimit() =>
        Assert.That(ProposalFiling.Validate(WithReason(new string('r', 501))).Keys, Is.EqualTo(new[] { "reason" }));

    [TestCase("PENDING")]
    [TestCase("REJECTED")]
    public void Should_AnswerAlreadyProposed_When_TheTitleIsWaitingOrRejected(string status) =>
        Assert.That(
            ProposalFiling.Refusal("  refunds LIST  ", [new ProposalStanding("Refunds list", status)]),
            Is.InstanceOf<ProposalWrite.AlreadyProposed>());

    [Test]
    public void Should_AllowTheTitle_When_ItsProposalWasAccepted() =>
        Assert.That(ProposalFiling.Refusal("Refunds list", [new ProposalStanding("Refunds list", "ACCEPTED")]), Is.Null);

    [Test]
    public void Should_AllowATenthProposal_When_NineAreWaiting() =>
        Assert.That(ProposalFiling.Refusal("Behaviour 10", Waiting(9)), Is.Null);

    [Test]
    public void Should_AnswerTooMany_When_TenAreWaiting() =>
        Assert.That(ProposalFiling.Refusal("Behaviour 11", Waiting(10)), Is.InstanceOf<ProposalWrite.TooMany>());

    [Test]
    public void Should_AnswerAlreadyProposed_When_ARepeatedTitleIsAlsoOverTheCap() =>
        Assert.That(ProposalFiling.Refusal("Behaviour 1", Waiting(10)), Is.InstanceOf<ProposalWrite.AlreadyProposed>());

    [Test]
    public void Should_NotCountARejectedProposal_When_TheCapIsJudged() =>
        Assert.That(ProposalFiling.Refusal("Behaviour 11", [.. Waiting(9), new ProposalStanding("Old", "REJECTED")]), Is.Null);

    [Test]
    public void Should_AddTheIssuesArea_When_TheCaseNamesNoClassification() =>
        Assert.That(
            ProposalFiling.WithArea(Request(), Payments, Vocabulary()).ClassificationValueIds,
            Is.EqualTo(new Guid?[] { Payments }));

    [Test]
    public void Should_AddTheIssuesArea_When_TheCaseNamesOnlyAnotherDimension() =>
        Assert.That(
            ProposalFiling.WithArea(Request() with { ClassificationValueIds = [Regression] }, Payments, Vocabulary())
                .ClassificationValueIds,
            Is.EqualTo(new Guid?[] { Regression, Payments }));

    [Test]
    public void Should_KeepTheCasesArea_When_ItNamesOne() =>
        Assert.That(
            ProposalFiling.WithArea(Request() with { ClassificationValueIds = [null, Exports] }, Payments, Vocabulary())
                .ClassificationValueIds,
            Is.EqualTo(new Guid?[] { null, Exports }));

    [Test]
    public void Should_LeaveTheCaseAlone_When_TheIssueHasNoArea() =>
        Assert.That(ProposalFiling.WithArea(Request(), null, Vocabulary()).ClassificationValueIds, Is.Null);

    [Test]
    public void Should_LeaveTheCaseAlone_When_TheAreaIsNotOneACaseMayTake() =>
        Assert.That(
            ProposalFiling.WithArea(Request(), Guid.Parse("0193f000-0000-7000-8000-00000000f6ff"), Vocabulary())
                .ClassificationValueIds,
            Is.Null);
}
