using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>Plan 043 §2's needs: production as a stage, failed as behind, and what a step goes without.</summary>
[TestFixture]
public sealed class NeedStageTests
{
    private static readonly Guid Frontend = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Backend = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Web = new("33333333-3333-3333-3333-333333333333");
    private static readonly Guid Api = new("44444444-4444-4444-4444-444444444444");

    private static NeedSide Needing(NeedStage stage = NeedStage.CUT) =>
        new(Web, null, stage == NeedStage.NOT_IN_RELEASE ? null : Frontend, stage, Failed: false);

    private static NeedSide Needed(NeedStage stage, bool failed = false) =>
        new(Api, null, stage == NeedStage.NOT_IN_RELEASE ? null : Backend, stage, failed);

    [TestCase(ReleaseStatus.CUT, true, false, NeedStage.CUT)]
    [TestCase(ReleaseStatus.CUT, true, true, NeedStage.PRODUCTION)]
    [TestCase(ReleaseStatus.CUT, false, true, NeedStage.NOT_IN_RELEASE)]
    [TestCase(ReleaseStatus.CLOSED, true, true, NeedStage.CLOSED)]
    public void Should_StandInProduction_When_TheCutReleaseIsMarked(
        ReleaseStatus status, bool included, bool inProduction, NeedStage stage) =>
        Assert.That(NeedCheck.StageOf(status, included, inProduction), Is.EqualTo(stage));

    [TestCase(NeedStage.OPEN, NeedStage.CLOSED, true, true)]
    [TestCase(NeedStage.OPEN, NeedStage.CUT, false, false)]
    [TestCase(NeedStage.PRODUCTION, NeedStage.CUT, false, true)]
    [TestCase(NeedStage.PRODUCTION, NeedStage.PRODUCTION, false, false)]
    [TestCase(NeedStage.CUT, NeedStage.PRODUCTION, false, false)]
    public void Should_BeBehind_When_TheNeededIssueHasFailedOrHasNotGotAsFar(
        NeedStage needing, NeedStage needed, bool failed, bool behind) =>
        Assert.That(NeedCheck.Behind(needing, needed, failed), Is.EqualTo(behind));

    [TestCase(false, false)]
    [TestCase(true, true)]
    public void Should_BeUnmetAtTheCut_When_TheNeededIssueInTestingHasFailed(bool failed, bool unmet) =>
        Assert.That(
            NeedCheck.Unmet(
                Needing(NeedStage.OPEN), Needed(NeedStage.CUT, failed), new HashSet<Guid> { Frontend }, new HashSet<Guid>()),
            Is.EqualTo(unmet));

    [TestCase(NeedStage.NOT_IN_RELEASE, NeedStage.PRODUCTION, true)]
    [TestCase(NeedStage.OPEN, NeedStage.PRODUCTION, true)]
    [TestCase(NeedStage.CUT, NeedStage.PRODUCTION, true)]
    [TestCase(NeedStage.PRODUCTION, NeedStage.PRODUCTION, false)]
    [TestCase(NeedStage.CLOSED, NeedStage.PRODUCTION, false)]
    [TestCase(NeedStage.PRODUCTION, NeedStage.CLOSED, true)]
    [TestCase(NeedStage.CLOSED, NeedStage.CLOSED, false)]
    public void Should_BeUnmet_When_TheNeededIssueStaysBelowTheStageTaken(NeedStage needed, NeedStage step, bool unmet) =>
        Assert.That(
            NeedCheck.UnmetAtStep(Needing(), Needed(needed), new HashSet<Guid> { Frontend }, step), Is.EqualTo(unmet));

    [TestCase(false, false)]
    [TestCase(true, true)]
    public void Should_BeUnmet_When_TheNeededIssueTakingTheStepHasFailed(bool failed, bool unmet) =>
        Assert.That(
            NeedCheck.UnmetAtStep(
                Needing(), Needed(NeedStage.CUT, failed), new HashSet<Guid> { Frontend, Backend }, NeedStage.CLOSED),
            Is.EqualTo(unmet));

    [TestCase(NeedStage.NOT_IN_RELEASE)]
    [TestCase(NeedStage.CUT)]
    public void Should_AskNothing_When_TheNeedingIssueTakesNoPartInTheStep(NeedStage needing) =>
        Assert.That(
            NeedCheck.UnmetAtStep(
                Needing(needing), Needed(NeedStage.OPEN), new HashSet<Guid> { Backend }, NeedStage.CLOSED),
            Is.False);
}
