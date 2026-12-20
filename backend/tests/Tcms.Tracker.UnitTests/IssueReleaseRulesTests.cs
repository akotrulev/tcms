using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.UnitTests;

/// <summary>
/// Plan 036's decision table (TP-049): level × stack none/active/archived × release none/open/cut/closed × intent. The two refusals
/// no API input reaches, <c>release-not-open</c> and <c>release-wrong-stack</c>, are the rows where the stack's open release is
/// missing, not open, or another stack's.
/// </summary>
[TestFixture]
public sealed class IssueReleaseRulesTests
{
    private static readonly Guid Backend = new("36000000-0000-4000-8000-000000000001");
    private static readonly Guid Frontend = new("36000000-0000-4000-8000-000000000002");
    private static readonly Guid BackendOpen = new("36000000-0000-4000-8000-0000000000a1");
    private static readonly Guid FrontendOpen = new("36000000-0000-4000-8000-0000000000a2");
    private static readonly Guid BackendOld = new("36000000-0000-4000-8000-0000000000a3");

    private static ReleaseSlot Open(Guid id, Guid stack) => new(id, stack, "2.4.0", ReleaseStatus.OPEN);

    private static StackFacts Active(Guid stack, Guid release) => new(stack, "Stack", false, Open(release, stack));

    private static StackFacts BackendActive => Active(Backend, BackendOpen);

    private static StackFacts FrontendActive => Active(Frontend, FrontendOpen);

    private static ReleaseSlot Old(ReleaseStatus status) => new(BackendOld, Backend, "2.3.0", status);

    private static IssuePlacement Tagged => new(Backend, null, false);

    private static IssuePlacement Targeting => new(Backend, BackendOpen, false);

    private static IssuePlacement In => new(Backend, BackendOpen, true);

    private static IssuePlacement Frozen => new(Backend, BackendOld, false);

    private static string? Refusal(PlacementDecision decision) => (decision as PlacementDecision.Refused)?.Type;

    private static IssuePlacement? Next(PlacementDecision decision) => (decision as PlacementDecision.Placed)?.Next;

    [Test]
    public void Should_RefuseAnEpic_When_ItIsGivenAStack()
    {
        var decision = IssueReleaseRules.Edit(true, IssuePlacement.None, null, StackChoice.Set(Backend), null, BackendActive);

        Assert.That(Refusal(decision), Is.EqualTo("epic-has-no-stack"));
    }

    [Test]
    public void Should_RefuseAnEpic_When_ItIsToldToTargetARelease()
    {
        var decision = IssueReleaseRules.Edit(true, IssuePlacement.None, null, StackChoice.Unsaid, IssueReleaseIntent.TARGET, null);

        Assert.That(Refusal(decision), Is.EqualTo("epic-has-no-stack"));
    }

    [Test]
    public void Should_LeaveAnEpicWithNothing_When_ItsStackIsClearedOrItsReleaseIsLeft()
    {
        var cleared = IssueReleaseRules.Edit(true, IssuePlacement.None, null, StackChoice.Clear, IssueReleaseIntent.NONE, null);

        Assert.That(Next(cleared), Is.EqualTo(IssuePlacement.None));
    }

    [TestCase(ReleaseStatus.CUT)]
    [TestCase(ReleaseStatus.CLOSED)]
    public void Should_KeepTheIssueAsItIs_When_NothingIsSentWhateverTheReleaseState(ReleaseStatus status)
    {
        var decision = IssueReleaseRules.Edit(false, Frozen, Old(status), StackChoice.Unsaid, null, null);

        Assert.That(Next(decision), Is.EqualTo(Frozen));
    }

    [Test]
    public void Should_SetTheStackAndNoRelease_When_AnActiveStackIsChosenOnAnIssueWithNone()
    {
        var decision = IssueReleaseRules.Edit(false, IssuePlacement.None, null, StackChoice.Set(Backend), null, BackendActive);

        Assert.That(Next(decision), Is.EqualTo(Tagged));
    }

    [Test]
    public void Should_RefuseWithStackArchived_When_AnArchivedStackIsChosen()
    {
        var archived = new StackFacts(Backend, "Legacy", true, null);

        var decision = IssueReleaseRules.Edit(false, IssuePlacement.None, null, StackChoice.Set(Backend), null, archived);

        Assert.That(Refusal(decision), Is.EqualTo("stack-archived"));
    }

    [Test]
    public void Should_KeepTheArchivedStack_When_TheIssueAlreadyCarriesItAndTheSameIdIsSent()
    {
        var archived = new StackFacts(Backend, "Legacy", true, null);

        var decision = IssueReleaseRules.Edit(false, Tagged, null, StackChoice.Set(Backend), null, archived);

        Assert.That(Next(decision), Is.EqualTo(Tagged));
    }

    [Test]
    public void Should_RefuseWithStackArchived_When_AnArchivedStackIsTargeted()
    {
        var archived = new StackFacts(Backend, "Legacy", true, null);

        var decision = IssueReleaseRules.Edit(false, Tagged, null, StackChoice.Unsaid, IssueReleaseIntent.TARGET, archived);

        Assert.That(Refusal(decision), Is.EqualTo("stack-archived"));
    }

    [Test]
    public void Should_RefuseWithStackArchived_When_TheStackMovesToAnArchivedStackWithNoRelease()
    {
        var archived = new StackFacts(Frontend, "Legacy", true, null);

        var decision = IssueReleaseRules.Edit(false, Targeting, null, StackChoice.Set(Frontend), IssueReleaseIntent.NONE, archived);

        Assert.That(Refusal(decision), Is.EqualTo("stack-archived"));
    }

    [Test]
    public void Should_RefuseWithReleaseNeedsStack_When_ATargetIsAskedOfAnIssueWithNoStack()
    {
        var decision = IssueReleaseRules.Edit(false, IssuePlacement.None, null, StackChoice.Unsaid, IssueReleaseIntent.TARGET, null);

        Assert.That(Refusal(decision), Is.EqualTo("release-needs-stack"));
    }

    [Test]
    public void Should_RefuseWithReleaseNeedsStack_When_TheStackIsClearedInTheSameEditAsATarget()
    {
        var decision = IssueReleaseRules.Edit(false, Tagged, null, StackChoice.Clear, IssueReleaseIntent.TARGET, null);

        Assert.That(Refusal(decision), Is.EqualTo("release-needs-stack"));
    }

    [Test]
    public void Should_TargetTheStacksOpenRelease_When_TargetIsSent()
    {
        var decision = IssueReleaseRules.Edit(false, Tagged, null, StackChoice.Unsaid, IssueReleaseIntent.TARGET, BackendActive);

        Assert.That(Next(decision), Is.EqualTo(Targeting));
    }

    [Test]
    public void Should_TargetTheNewStacksOpenRelease_When_StackAndTargetAreSentTogether()
    {
        var decision = IssueReleaseRules.Edit(
            false, IssuePlacement.None, null, StackChoice.Set(Frontend), IssueReleaseIntent.TARGET, FrontendActive);

        Assert.That(Next(decision), Is.EqualTo(new IssuePlacement(Frontend, FrontendOpen, false)));
    }

    [Test]
    public void Should_KeepTheWorkIn_When_TargetIsSentToAnIssueAlreadyIn()
    {
        var decision = IssueReleaseRules.Edit(false, In, Open(BackendOpen, Backend), StackChoice.Unsaid, IssueReleaseIntent.TARGET, BackendActive);

        Assert.That(Next(decision), Is.EqualTo(In));
    }

    [Test]
    public void Should_RefuseWithReleaseNotOpen_When_TheStackHasNoOpenRelease()
    {
        var bare = new StackFacts(Backend, "Backend", false, null);

        var decision = IssueReleaseRules.Edit(false, Tagged, null, StackChoice.Unsaid, IssueReleaseIntent.TARGET, bare);

        Assert.That(Refusal(decision), Is.EqualTo("release-not-open"));
    }

    [Test]
    public void Should_RefuseWithReleaseNotOpen_When_TheReleaseOfferedIsCut()
    {
        var cut = new StackFacts(Backend, "Backend", false, Old(ReleaseStatus.CUT));

        var decision = IssueReleaseRules.Edit(false, Tagged, null, StackChoice.Unsaid, IssueReleaseIntent.TARGET, cut);

        Assert.That(Refusal(decision), Is.EqualTo("release-not-open"));
    }

    [Test]
    public void Should_RefuseWithReleaseWrongStack_When_TheReleaseOfferedBelongsToAnotherStack()
    {
        var crossed = new StackFacts(Backend, "Backend", false, Open(FrontendOpen, Frontend));

        var decision = IssueReleaseRules.Edit(false, Tagged, null, StackChoice.Unsaid, IssueReleaseIntent.TARGET, crossed);

        Assert.That(Refusal(decision), Is.EqualTo("release-wrong-stack"));
    }

    [Test]
    public void Should_LeaveTheReleaseAndKeepTheStack_When_NoneIsSent()
    {
        var decision = IssueReleaseRules.Edit(false, In, Open(BackendOpen, Backend), StackChoice.Unsaid, IssueReleaseIntent.NONE, null);

        Assert.That(Next(decision), Is.EqualTo(Tagged));
    }

    [Test]
    public void Should_MoveATargetingIssueToTheNewStacksOpenRelease_When_TheStackChanges()
    {
        var decision = IssueReleaseRules.Edit(
            false, Targeting, Open(BackendOpen, Backend), StackChoice.Set(Frontend), null, FrontendActive);

        Assert.That(Next(decision), Is.EqualTo(new IssuePlacement(Frontend, FrontendOpen, false)));
    }

    [Test]
    public void Should_MoveAnIncludedIssueStillIn_When_TheStackChanges()
    {
        var decision = IssueReleaseRules.Edit(false, In, Open(BackendOpen, Backend), StackChoice.Set(Frontend), null, FrontendActive);

        Assert.That(Next(decision), Is.EqualTo(new IssuePlacement(Frontend, FrontendOpen, true)));
    }

    [Test]
    public void Should_GainNoRelease_When_TheStackChangesOnAnIssueWithNone()
    {
        var decision = IssueReleaseRules.Edit(false, Tagged, null, StackChoice.Set(Frontend), null, FrontendActive);

        Assert.That(Next(decision), Is.EqualTo(new IssuePlacement(Frontend, null, false)));
    }

    [Test]
    public void Should_DropTheRelease_When_TheStackChangesWithNone()
    {
        var decision = IssueReleaseRules.Edit(
            false, In, Open(BackendOpen, Backend), StackChoice.Set(Frontend), IssueReleaseIntent.NONE, FrontendActive);

        Assert.That(Next(decision), Is.EqualTo(new IssuePlacement(Frontend, null, false)));
    }

    [Test]
    public void Should_ClearTheReleaseWithTheStack_When_TheStackIsCleared()
    {
        var decision = IssueReleaseRules.Edit(false, In, Open(BackendOpen, Backend), StackChoice.Clear, null, null);

        Assert.That(Next(decision), Is.EqualTo(IssuePlacement.None));
    }

    [TestCase(ReleaseStatus.CUT, "stack")]
    [TestCase(ReleaseStatus.CLOSED, "stack")]
    [TestCase(ReleaseStatus.CUT, "clear")]
    [TestCase(ReleaseStatus.CLOSED, "clear")]
    [TestCase(ReleaseStatus.CUT, "none")]
    [TestCase(ReleaseStatus.CLOSED, "none")]
    [TestCase(ReleaseStatus.CUT, "target")]
    [TestCase(ReleaseStatus.CLOSED, "target")]
    public void Should_RefuseWithReleaseFrozen_When_TheIssueIsInACutOrClosedReleaseAndAnythingChanges(ReleaseStatus status, string change)
    {
        var choice = change switch
        {
            "stack" => StackChoice.Set(Frontend),
            "clear" => StackChoice.Clear,
            _ => StackChoice.Unsaid,
        };
        IssueReleaseIntent? intent = change switch
        {
            "none" => IssueReleaseIntent.NONE,
            "target" => IssueReleaseIntent.TARGET,
            _ => null,
        };

        var decision = IssueReleaseRules.Edit(false, Frozen, Old(status), choice, intent, FrontendActive);

        Assert.That(Refusal(decision), Is.EqualTo("release-frozen"));
    }

    [Test]
    public void Should_AcceptTheSameStackAgain_When_TheIssueIsInACutRelease()
    {
        var decision = IssueReleaseRules.Edit(false, Frozen, Old(ReleaseStatus.CUT), StackChoice.Set(Backend), null, BackendActive);

        Assert.That(Next(decision), Is.EqualTo(Frozen));
    }

    [Test]
    public void Should_Throw_When_TheFactsOfTheStackAreMissing()
    {
        Assert.Throws<ArgumentException>(() =>
            IssueReleaseRules.Edit(false, Tagged, null, StackChoice.Unsaid, IssueReleaseIntent.TARGET, null));
    }

    [Test]
    public void Should_Throw_When_TheFactsAreOfAnotherStack()
    {
        Assert.Throws<ArgumentException>(() =>
            IssueReleaseRules.Edit(false, Tagged, null, StackChoice.Unsaid, IssueReleaseIntent.TARGET, FrontendActive));
    }

    [Test]
    public void Should_ReadTheStackTheIssueEndsIn_When_AChoiceIsMadeOrNot()
    {
        Assert.Multiple(() =>
        {
            Assert.That(IssueReleaseRules.StackAfter(Tagged, StackChoice.Unsaid), Is.EqualTo(Backend));
            Assert.That(IssueReleaseRules.StackAfter(Tagged, StackChoice.Set(Frontend)), Is.EqualTo(Frontend));
            Assert.That(IssueReleaseRules.StackAfter(Tagged, StackChoice.Clear), Is.Null);
        });
    }

    [Test]
    public void Should_RefuseAnEpic_When_Included()
    {
        var decision = IssueReleaseRules.Include(true, IssuePlacement.None, null, null);

        Assert.That(Refusal(decision), Is.EqualTo("epic-has-no-stack"));
    }

    [Test]
    public void Should_RefuseWithReleaseNeedsStack_When_AnIssueWithNoStackIsIncluded()
    {
        var decision = IssueReleaseRules.Include(false, IssuePlacement.None, null, null);

        Assert.That(Refusal(decision), Is.EqualTo("release-needs-stack"));
    }

    [TestCase(ReleaseStatus.CUT)]
    [TestCase(ReleaseStatus.CLOSED)]
    public void Should_RefuseWithReleaseFrozen_When_AnIssueInACutOrClosedReleaseIsIncluded(ReleaseStatus status)
    {
        var decision = IssueReleaseRules.Include(false, Frozen, Old(status), null);

        Assert.That(Refusal(decision), Is.EqualTo("release-frozen"));
    }

    [Test]
    public void Should_SetTheWorkIn_When_ATargetingIssueIsIncluded()
    {
        var decision = IssueReleaseRules.Include(false, Targeting, Open(BackendOpen, Backend), null);

        Assert.That(Next(decision), Is.EqualTo(In));
    }

    [Test]
    public void Should_AnswerUnchanged_When_AnIncludedIssueIsIncludedAgain()
    {
        var decision = IssueReleaseRules.Include(false, In, Open(BackendOpen, Backend), null);

        Assert.That(Next(decision), Is.EqualTo(In));
    }

    [Test]
    public void Should_TargetFirstThenSetIn_When_AnIssueWithAStackButNoReleaseIsIncluded()
    {
        var decision = IssueReleaseRules.Include(false, Tagged, null, BackendActive);

        Assert.That(Next(decision), Is.EqualTo(In));
    }

    [Test]
    public void Should_RefuseWithStackArchived_When_TheStackIsArchivedAndNoReleaseIsHeld()
    {
        var archived = new StackFacts(Backend, "Legacy", true, null);

        var decision = IssueReleaseRules.Include(false, Tagged, null, archived);

        Assert.That(Refusal(decision), Is.EqualTo("stack-archived"));
    }

    [Test]
    public void Should_RefuseWithReleaseNotOpen_When_TheStackHasNoOpenReleaseToIncludeIn()
    {
        var bare = new StackFacts(Backend, "Backend", false, null);

        var decision = IssueReleaseRules.Include(false, Tagged, null, bare);

        Assert.That(Refusal(decision), Is.EqualTo("release-not-open"));
    }

    [Test]
    public void Should_RefuseWithReleaseWrongStack_When_TheOpenReleaseOfferedIsAnotherStacks()
    {
        var crossed = new StackFacts(Backend, "Backend", false, Open(FrontendOpen, Frontend));

        var decision = IssueReleaseRules.Include(false, Tagged, null, crossed);

        Assert.That(Refusal(decision), Is.EqualTo("release-wrong-stack"));
    }

    [Test]
    public void Should_TakeTheWorkOutAndKeepTheTarget_When_AnIncludedIssueIsExcluded()
    {
        var decision = IssueReleaseRules.Exclude(In, Open(BackendOpen, Backend));

        Assert.That(Next(decision), Is.EqualTo(Targeting));
    }

    [TestCase("targeting")]
    [TestCase("tagged")]
    [TestCase("none")]
    public void Should_AnswerUnchanged_When_AnIssueNotInAReleaseIsExcluded(string state)
    {
        var current = state switch
        {
            "targeting" => Targeting,
            "tagged" => Tagged,
            _ => IssuePlacement.None,
        };

        var decision = IssueReleaseRules.Exclude(current, null);

        Assert.That(Next(decision), Is.EqualTo(current));
    }

    [TestCase(ReleaseStatus.CUT)]
    [TestCase(ReleaseStatus.CLOSED)]
    public void Should_RefuseWithReleaseFrozen_When_AnIssueInACutOrClosedReleaseIsExcluded(ReleaseStatus status)
    {
        var decision = IssueReleaseRules.Exclude(Frozen, Old(status));

        Assert.That(Refusal(decision), Is.EqualTo("release-frozen"));
    }

    [Test]
    public void Should_NameTheVersionAndTheState_When_AReleaseIsFrozen()
    {
        var decision = (PlacementDecision.Refused)IssueReleaseRules.Exclude(Frozen, Old(ReleaseStatus.CLOSED));

        Assert.That(decision.Detail, Does.Contain("2.3.0").And.Contain("closed"));
    }
}
