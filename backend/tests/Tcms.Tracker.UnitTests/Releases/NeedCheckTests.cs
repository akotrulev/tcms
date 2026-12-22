using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>Plan 042 §2's stage, behind and unmet tables.</summary>
[TestFixture]
public sealed class NeedCheckTests
{
    private static readonly Guid Frontend = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Backend = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Api7 = new("33333333-3333-3333-3333-333333333333");
    private static readonly Guid Web12 = new("44444444-4444-4444-4444-444444444444");
    private static readonly Guid Story = new("55555555-5555-5555-5555-555555555555");

    private static NeedSide Web(NeedStage stage = NeedStage.OPEN, Guid? parent = null) =>
        new(Web12, parent, stage == NeedStage.NOT_IN_RELEASE ? null : Frontend, stage, Failed: false);

    private static NeedSide Api(NeedStage stage = NeedStage.OPEN, Guid? parent = null) =>
        new(Api7, parent, stage == NeedStage.NOT_IN_RELEASE ? null : Backend, stage, Failed: false);

    private static bool Unmet(NeedSide needing, NeedSide needed, Guid[] cutting, params Guid[] held) =>
        NeedCheck.Unmet(needing, needed, cutting.ToHashSet(), held.ToHashSet());

    [TestCase(ReleaseStatus.OPEN, true, NeedStage.OPEN)]
    [TestCase(ReleaseStatus.CUT, true, NeedStage.CUT)]
    [TestCase(ReleaseStatus.CLOSED, true, NeedStage.CLOSED)]
    [TestCase(ReleaseStatus.OPEN, false, NeedStage.NOT_IN_RELEASE)]
    [TestCase(null, true, NeedStage.NOT_IN_RELEASE)]
    [TestCase(null, false, NeedStage.NOT_IN_RELEASE)]
    public void Should_StandAtItsReleasesStatus_When_TheWorkIsInTheRelease(ReleaseStatus? release, bool included, NeedStage stage) =>
        Assert.That(NeedCheck.StageOf(release, included, inProduction: false), Is.EqualTo(stage));

    [TestCase(NeedStage.NOT_IN_RELEASE, NeedStage.NOT_IN_RELEASE, true)]
    [TestCase(NeedStage.NOT_IN_RELEASE, NeedStage.OPEN, false)]
    [TestCase(NeedStage.NOT_IN_RELEASE, NeedStage.CUT, false)]
    [TestCase(NeedStage.NOT_IN_RELEASE, NeedStage.CLOSED, false)]
    [TestCase(NeedStage.OPEN, NeedStage.NOT_IN_RELEASE, true)]
    [TestCase(NeedStage.OPEN, NeedStage.OPEN, false)]
    [TestCase(NeedStage.OPEN, NeedStage.CUT, false)]
    [TestCase(NeedStage.OPEN, NeedStage.CLOSED, false)]
    [TestCase(NeedStage.CUT, NeedStage.NOT_IN_RELEASE, true)]
    [TestCase(NeedStage.CUT, NeedStage.OPEN, true)]
    [TestCase(NeedStage.CUT, NeedStage.CUT, false)]
    [TestCase(NeedStage.CUT, NeedStage.CLOSED, false)]
    [TestCase(NeedStage.CLOSED, NeedStage.NOT_IN_RELEASE, true)]
    [TestCase(NeedStage.CLOSED, NeedStage.OPEN, true)]
    [TestCase(NeedStage.CLOSED, NeedStage.CUT, true)]
    [TestCase(NeedStage.CLOSED, NeedStage.CLOSED, false)]
    public void Should_BeBehind_When_TheNeededIssueHasNotGotAsFar(NeedStage needing, NeedStage needed, bool behind) =>
        Assert.That(NeedCheck.Behind(needing, needed, neededFailed: false), Is.EqualTo(behind));

    [Test]
    public void Should_BeUnmet_When_OnlyTheNeedingIssuesReleaseIsCut() =>
        Assert.That(Unmet(Web(), Api(), [Frontend]), Is.True);

    [Test]
    public void Should_BeMet_When_BothReleasesAreCut() =>
        Assert.That(Unmet(Web(), Api(), [Frontend, Backend]), Is.False);

    [Test]
    public void Should_BeUnmet_When_TheNeededIssueIsHeldBack() =>
        Assert.That(Unmet(Web(), Api(), [Frontend, Backend], Api7), Is.True);

    [Test]
    public void Should_BeMet_When_TheNeedingIssueIsHeldBack() =>
        Assert.That(Unmet(Web(), Api(), [Frontend, Backend], Web12), Is.False);

    [Test]
    public void Should_BeMet_When_OnlyTheNeededIssuesReleaseIsCut() =>
        Assert.That(Unmet(Web(), Api(), [Backend]), Is.False);

    [Test]
    public void Should_BeMet_When_TheNeedingIssueIsInNoRelease() =>
        Assert.That(Unmet(Web(NeedStage.NOT_IN_RELEASE), Api(), [Frontend]), Is.False);

    [Test]
    public void Should_BeUnmet_When_TheNeededIssueIsInNoRelease() =>
        Assert.That(Unmet(Web(), Api(NeedStage.NOT_IN_RELEASE), [Frontend, Backend]), Is.True);

    [TestCase(NeedStage.CUT)]
    [TestCase(NeedStage.CLOSED)]
    public void Should_BeMet_When_TheNeededIssueHasAlreadyGoneToTesting(NeedStage stage) =>
        Assert.That(Unmet(Web(), Api(stage), [Frontend]), Is.False);

    [Test]
    public void Should_BeMet_When_TheNeedingTasksStoryIsHeldBack() =>
        Assert.That(Unmet(Web(parent: Story), Api(), [Frontend], Story), Is.False);

    [Test]
    public void Should_BeUnmet_When_TheNeededTasksStoryIsHeldBack() =>
        Assert.That(Unmet(Web(), Api(parent: Story), [Frontend, Backend], Story), Is.True);
}
