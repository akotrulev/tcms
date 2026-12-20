using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.UnitTests.Workflow;

/// <summary>
/// Plan 037 §2's release effect (TP-094): every row of the table, over 0, 1 and 2 active stacks, an open or a cut release, an epic or
/// not, and a DONE-kind status that holds no role.
/// </summary>
[TestFixture]
public sealed class ReleaseEffectTests
{
    private static readonly Guid Backend = new("37000000-0000-4000-8000-000000000001");
    private static readonly Guid Frontend = new("37000000-0000-4000-8000-000000000002");
    private static readonly Guid BackendOpen = new("37000000-0000-4000-8000-0000000000a1");
    private static readonly Guid BackendOld = new("37000000-0000-4000-8000-0000000000a3");

    private static ReleaseSlot Open => new(BackendOpen, Backend, "1.1.0", ReleaseStatus.OPEN);

    private static ReleaseSlot Cut => new(BackendOld, Backend, "1.0.0", ReleaseStatus.CUT);

    private static ReleaseSlot Closed => new(BackendOld, Backend, "1.0.0", ReleaseStatus.CLOSED);

    private static StackFacts ActiveBackend => new(Backend, "Backend", false, Open);

    private static StackFacts ArchivedBackend => new(Backend, "Backend", true, null);

    private static StackFacts BackendWithoutOpenRelease => new(Backend, "Backend", false, null);

    private static IssuePlacement Untagged => IssuePlacement.None;

    private static IssuePlacement Tagged => new(Backend, null, false);

    private static IssuePlacement Targeting => new(Backend, BackendOpen, false);

    private static IssuePlacement In => new(Backend, BackendOpen, true);

    private static IssuePlacement InCut => new(Backend, BackendOld, true);

    private static IssuePlacement TaggedForCut => new(Backend, BackendOld, false);

    private static IssuePlacement EnterDone(IssuePlacement current, ReleaseSlot? release, StackFacts? stack) =>
        ReleaseMembership.Effect(IssueStatusRole.IN_REVIEW, IssueStatusRole.DONE, current, release, stack);

    private static IssuePlacement LeaveDone(IssuePlacement current, ReleaseSlot? release, IssueStatusRole? to = IssueStatusRole.WORKING) =>
        ReleaseMembership.Effect(IssueStatusRole.DONE, to, current, release, null);

    [Test]
    public void Should_TargetAndIncludeInTheStacksOpenRelease_When_AnIssueWithAStackEntersDone() =>
        Assert.That(EnterDone(Tagged, null, ActiveBackend), Is.EqualTo(In));

    [Test]
    public void Should_Include_When_AnIssueAlreadyTargetingTheOpenReleaseEntersDone() =>
        Assert.That(EnterDone(Targeting, Open, ActiveBackend), Is.EqualTo(In));

    [Test]
    public void Should_KeepTheStamp_When_AnIncludedIssueEntersDoneAgainFromAnotherDoneKindStatus() =>
        Assert.That(EnterDone(In, Open, ActiveBackend), Is.EqualTo(In));

    [TestCase(ReleaseStatus.CUT)]
    [TestCase(ReleaseStatus.CLOSED)]
    public void Should_ChangeNothing_When_TheIssueIsInACutOrClosedRelease(ReleaseStatus status)
    {
        var release = status == ReleaseStatus.CUT ? Cut : Closed;

        Assert.That(EnterDone(TaggedForCut, release, ActiveBackend), Is.EqualTo(TaggedForCut));
    }

    [Test]
    public void Should_ChangeNothing_When_TheStacksIsArchived() =>
        Assert.That(EnterDone(Tagged, null, ArchivedBackend), Is.EqualTo(Tagged));

    [Test]
    public void Should_ChangeNothing_When_TheStackHasNoOpenRelease() =>
        Assert.That(EnterDone(Tagged, null, BackendWithoutOpenRelease), Is.EqualTo(Tagged));

    [Test]
    public void Should_SetTheOnlyActiveStackAndInclude_When_AnUntaggedIssueEntersDone() =>
        Assert.That(EnterDone(Untagged, null, ActiveBackend), Is.EqualTo(In));

    [Test]
    public void Should_ChangeNothing_When_NoStackIsToBeRead() =>
        Assert.That(EnterDone(Untagged, null, null), Is.EqualTo(Untagged));

    [Test]
    public void Should_ClearTheStampAndKeepTheTarget_When_AnIncludedIssueLeavesDoneWhileTheReleaseIsOpen() =>
        Assert.That(LeaveDone(In, Open), Is.EqualTo(Targeting));

    [TestCase(IssueStatusRole.WORKING)]
    [TestCase(IssueStatusRole.IN_REVIEW)]
    [TestCase(IssueStatusRole.TO_DO)]
    [TestCase(null)]
    public void Should_ClearTheStamp_When_TheIssueLeavesDoneForAnyOtherStatus(IssueStatusRole? to) =>
        Assert.That(LeaveDone(In, Open, to), Is.EqualTo(Targeting));

    [TestCase(ReleaseStatus.CUT)]
    [TestCase(ReleaseStatus.CLOSED)]
    public void Should_KeepTheStamp_When_TheIssueLeavesDoneFromACutOrClosedRelease(ReleaseStatus status)
    {
        var release = status == ReleaseStatus.CUT ? Cut : Closed;

        Assert.That(LeaveDone(InCut, release), Is.EqualTo(InCut));
    }

    [Test]
    public void Should_ChangeNothing_When_TheIssueLeavesDoneWithNoRelease() =>
        Assert.That(LeaveDone(Tagged, null), Is.EqualTo(Tagged));

    [Test]
    public void Should_ChangeNothing_When_TheIssueLeavesDoneWithOnlyATarget() =>
        Assert.That(LeaveDone(Targeting, Open), Is.EqualTo(Targeting));

    [TestCase(IssueStatusRole.TO_DO, IssueStatusRole.WORKING)]
    [TestCase(IssueStatusRole.WORKING, IssueStatusRole.IN_REVIEW)]
    [TestCase(IssueStatusRole.IN_REVIEW, IssueStatusRole.TO_DO)]
    [TestCase(null, IssueStatusRole.WORKING)]
    public void Should_ChangeNothing_When_NeitherStatusIsTheDoneRole(IssueStatusRole? from, IssueStatusRole? to) =>
        Assert.That(ReleaseMembership.Effect(from, to, In, Open, ActiveBackend), Is.EqualTo(In));

    [Test]
    public void Should_ShipNothing_When_AnIssueEntersADoneKindStatusThatHoldsNoRole() =>
        Assert.That(ReleaseMembership.Effect(IssueStatusRole.WORKING, null, Tagged, null, ActiveBackend), Is.EqualTo(Tagged));

    [Test]
    public void Should_ChangeNothing_When_TheDoneRoleIsLeftAndEnteredAtOnce() =>
        Assert.That(
            ReleaseMembership.Effect(IssueStatusRole.DONE, IssueStatusRole.DONE, In, Open, ActiveBackend), Is.EqualTo(In));

    [Test]
    public void Should_NameTheIssuesOwnStack_When_ItHasOne() =>
        Assert.That(ReleaseMembership.StackToRead(false, Tagged, [Backend, Frontend]), Is.EqualTo(Backend));

    [Test]
    public void Should_NameTheOnlyActiveStack_When_AnIssueHasNone() =>
        Assert.That(ReleaseMembership.StackToRead(false, Untagged, [Backend]), Is.EqualTo(Backend));

    [Test]
    public void Should_NameNoStack_When_AnIssueHasNoneAndTheProjectHasSeveral() =>
        Assert.That(ReleaseMembership.StackToRead(false, Untagged, [Backend, Frontend]), Is.Null);

    [Test]
    public void Should_NameNoStack_When_AnIssueHasNoneAndTheProjectHasNoActiveStack() =>
        Assert.That(ReleaseMembership.StackToRead(false, Untagged, []), Is.Null);

    [Test]
    public void Should_NameNoStack_When_TheIssueIsAnEpicInAOneStackProject() =>
        Assert.That(ReleaseMembership.StackToRead(true, Untagged, [Backend]), Is.Null);

    [TestCase(IssueStatusRole.DONE, IssueStatusRole.WORKING, false, true)]
    [TestCase(IssueStatusRole.WORKING, IssueStatusRole.DONE, true, false)]
    [TestCase(IssueStatusRole.DONE, IssueStatusRole.DONE, false, false)]
    [TestCase(IssueStatusRole.WORKING, IssueStatusRole.IN_REVIEW, false, false)]
    public void Should_ClassifyTheMove_When_ItEntersOrLeavesTheDoneRole(
        IssueStatusRole from, IssueStatusRole to, bool enters, bool leaves)
    {
        Assert.Multiple(() =>
        {
            Assert.That(ReleaseMembership.Enters(from, to), Is.EqualTo(enters), "enters");
            Assert.That(ReleaseMembership.Leaves(from, to), Is.EqualTo(leaves), "leaves");
        });
    }
}
