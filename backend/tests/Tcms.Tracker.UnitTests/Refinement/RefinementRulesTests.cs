using Tcms.Http.Contract;
using Tcms.Tracker.Refinement;

namespace Tcms.Tracker.UnitTests.Refinement;

/// <summary>Plan 048 §2's tables (test plan TP-073–TP-088).</summary>
[TestFixture]
public sealed class RefinementRulesTests
{
    [TestCase(false, false, false, RefinementBlocker.NOT_REFINABLE, TestName = "Should_SayNotRefinable_When_OnlyTheTypeIsWrong")]
    [TestCase(false, true, true, RefinementBlocker.NOT_REFINABLE, TestName = "Should_SayNotRefinable_When_AlsoDoneAndFrozen")]
    [TestCase(true, true, false, RefinementBlocker.DONE, TestName = "Should_SayDone_When_TheStatusIsDone")]
    [TestCase(true, true, true, RefinementBlocker.DONE, TestName = "Should_SayDone_When_AlsoFrozen")]
    [TestCase(true, false, true, RefinementBlocker.RELEASE_FROZEN, TestName = "Should_SayFrozen_When_TheReleaseIsCutOrClosed")]
    public void Should_AnswerTheFirstBlockerThatApplies(bool needsRefinement, bool done, bool frozen, RefinementBlocker expected) =>
        Assert.That(RefinementRules.Blocker(needsRefinement, done, frozen), Is.EqualTo(expected));

    [Test]
    public void Should_BlockNothing_When_TheIssueIsRefinableOpenAndUnfrozen() =>
        Assert.That(RefinementRules.Blocker(needsRefinement: true, done: false, frozen: false), Is.Null);

    [TestCase(IssueLevel.STORY, IssueLevel.TASK, false, true)]
    [TestCase(IssueLevel.STORY, IssueLevel.TASK, true, true)]
    [TestCase(IssueLevel.EPIC, IssueLevel.STORY, true, false)]
    [TestCase(IssueLevel.EPIC, IssueLevel.STORY, false, true)]
    public void Should_SayWhetherTheChildNeedsAStack_When_TheLevelsAllowIt(
        IssueLevel refined, IssueLevel child, bool childNeedsRefinement, bool needsStack) =>
        Assert.That(RefinementRules.ChildNeedsStack(refined, child, childNeedsRefinement), Is.EqualTo(needsStack));

    [TestCase(IssueLevel.STORY, IssueLevel.STORY)]
    [TestCase(IssueLevel.STORY, IssueLevel.EPIC)]
    [TestCase(IssueLevel.EPIC, IssueLevel.TASK)]
    [TestCase(IssueLevel.EPIC, IssueLevel.EPIC)]
    [TestCase(IssueLevel.TASK, IssueLevel.TASK)]
    public void Should_AllowNoChild_When_TheLevelsDoNotFollow(IssueLevel refined, IssueLevel child) =>
        Assert.That(RefinementRules.ChildNeedsStack(refined, child, childNeedsRefinement: false), Is.Null);

    [Test]
    public void Should_LeaveTheStackEmpty_When_TheProjectHasNoActiveStack()
    {
        var plan = RefinementRules.Plan(Filings.Of(issues: [Filings.Issue("Parse", stack: null)]), Filings.Facts(stacks: []));

        Assert.That(plan.Items.Select(item => item.StackId), Is.EqualTo(new Guid?[] { null }));
    }

    [Test]
    public void Should_FillTheStackIn_When_TheProjectHasOneActiveStack()
    {
        var plan = RefinementRules.Plan(
            Filings.Of(issues: [Filings.Issue("Parse", stack: null)]),
            Filings.Facts(stacks: [new ActiveStack(Filings.Backend, "Backend")]));

        Assert.That(plan.Items.Select(item => item.StackId), Is.EqualTo(new Guid?[] { Filings.Backend }));
    }

    [Test]
    public void Should_TakeTheNamedStackAndType_When_TheirCaseDiffers()
    {
        var plan = RefinementRules.Plan(
            Filings.Of(issues: [Filings.Issue("Parse", stack: "frontEND", type: "sub-TASK")]), Filings.Facts());

        Assert.That(
            plan.Items.Select(item => (item.TypeId, item.StackId)),
            Is.EqualTo(new[] { ((Guid?)Filings.SubTask.Id, (Guid?)Filings.Frontend) }));
    }

    [TestCase("Epic", "Backend", RefinementSkipReason.TYPE_NOT_ALLOWED)]
    [TestCase("Sub-task", "Ghost", RefinementSkipReason.STACK_UNKNOWN)]
    [TestCase("Story", "Backend", RefinementSkipReason.STACK_NOT_ALLOWED)]
    [TestCase("Sub-task", null, RefinementSkipReason.STACK_REQUIRED)]
    public void Should_SkipTheIssue_When_ItsTypeOrStackDoNotFit(string type, string? stack, RefinementSkipReason reason)
    {
        var plan = RefinementRules.Plan(Filings.Of(issues: [Filings.Issue("Parse", stack, type)]), Filings.Facts());

        Assert.Multiple(() =>
        {
            Assert.That(plan.Outcomes.Select(outcome => outcome.Skipped), Is.EqualTo(new RefinementSkipReason?[] { reason }));
            Assert.That(plan.Items, Is.Empty);
        });
    }

    [TestCase("a ROW   with no amount")]
    [TestCase("  A row with no amount ")]
    [TestCase("Add the\timport endpoint")]
    public void Should_SkipAsExists_When_ACriterionOrALiveChildSaysItInAnotherSpacingOrCase(string text)
    {
        var facts = Filings.Facts(
            criteria: ["A row with no amount"], children: [new LiveChild("PAY-3", "Add the import endpoint", Filings.Backend)]);

        var plan = RefinementRules.Plan(Filings.Of(criteria: [text], issues: [Filings.Issue(text)]), facts);

        Assert.That(
            plan.Outcomes.Select(outcome => outcome.Skipped),
            Is.EqualTo(new RefinementSkipReason?[] { RefinementSkipReason.EXISTS, RefinementSkipReason.EXISTS }));
    }

    [Test]
    public void Should_SkipAsRejectedBefore_When_TheSameKindAndTextWasRejected()
    {
        var facts = Filings.Facts(rejected: [new RejectedText(RefinementItemKind.CRITERION, "Parse the file")]);

        var plan = RefinementRules.Plan(
            Filings.Of(criteria: ["parse  THE file"], issues: [Filings.Issue("Parse the file")]), facts);

        Assert.That(
            plan.Outcomes.Select(outcome => outcome.Skipped),
            Is.EqualTo(new RefinementSkipReason?[] { RefinementSkipReason.REJECTED_BEFORE, null }));
    }

    [Test]
    public void Should_SkipTheSecondAsDuplicate_When_OneKindSaysATextTwice()
    {
        var plan = RefinementRules.Plan(
            Filings.Of(criteria: ["Log uploads", "log  UPLOADS"], issues: [Filings.Issue("Log uploads"), Filings.Issue("Log uploads")]),
            Filings.Facts());

        Assert.That(
            plan.Outcomes.Select(outcome => outcome.Skipped),
            Is.EqualTo(new RefinementSkipReason?[] { null, RefinementSkipReason.DUPLICATE, null, RefinementSkipReason.DUPLICATE }));
    }

    [Test]
    public void Should_AddTheSecond_When_TheFirstWithThatTitleWasSkippedForItsStack()
    {
        var plan = RefinementRules.Plan(
            Filings.Of(issues: [Filings.Issue("Parse", stack: "Ghost"), Filings.Issue("Parse")]), Filings.Facts());

        Assert.That(
            plan.Outcomes.Select(outcome => outcome.Skipped),
            Is.EqualTo(new RefinementSkipReason?[] { RefinementSkipReason.STACK_UNKNOWN, null }));
    }

    [TestCase(14, 0)]
    [TestCase(15, 0)]
    [TestCase(16, 1)]
    public void Should_SkipTheSurplusCriteria_When_ThereAreMoreThanFifteen(int filed, int tooMany)
    {
        var plan = RefinementRules.Plan(Filings.Of(criteria: Filings.Numbered("Rule", filed)), Filings.Facts());

        Assert.That(plan.Outcomes.Count(outcome => outcome.Skipped == RefinementSkipReason.TOO_MANY), Is.EqualTo(tooMany));
    }

    [TestCase(11, 0)]
    [TestCase(12, 0)]
    [TestCase(13, 1)]
    public void Should_SkipTheSurplusIssues_When_ThereAreMoreThanTwelve(int filed, int tooMany)
    {
        var issues = Filings.Numbered("Step", filed).Select(title => Filings.Issue(title)).ToList();

        var plan = RefinementRules.Plan(Filings.Of(issues: issues), Filings.Facts());

        Assert.That(plan.Outcomes.Count(outcome => outcome.Skipped == RefinementSkipReason.TOO_MANY), Is.EqualTo(tooMany));
    }

    [Test]
    public void Should_GiveASkippedItemNoPlace_When_TheRoundIsFilled()
    {
        var plan = RefinementRules.Plan(
            Filings.Of(criteria: ["Already there", .. Filings.Numbered("Rule", 15)]),
            Filings.Facts(criteria: ["Already there"]));

        Assert.Multiple(() =>
        {
            Assert.That(plan.Items, Has.Count.EqualTo(15));
            Assert.That(plan.Outcomes.Count(outcome => outcome.Skipped == RefinementSkipReason.TOO_MANY), Is.Zero);
        });
    }

    [TestCase("Epic", "Ghost", "Old", RefinementSkipReason.TYPE_NOT_ALLOWED)]
    [TestCase("Sub-task", "Ghost", "Old", RefinementSkipReason.STACK_UNKNOWN)]
    [TestCase("Story", "Backend", "Old", RefinementSkipReason.STACK_NOT_ALLOWED)]
    [TestCase("Sub-task", null, "Old", RefinementSkipReason.STACK_REQUIRED)]
    [TestCase("Sub-task", "Backend", "Old", RefinementSkipReason.EXISTS)]
    public void Should_AnswerTheEarlierReason_When_TwoApply(
        string type, string? stack, string title, RefinementSkipReason reason)
    {
        var facts = Filings.Facts(criteria: ["Old"], rejected: [new RejectedText(RefinementItemKind.ISSUE, "Old")]);

        var plan = RefinementRules.Plan(Filings.Of(issues: [Filings.Issue(title, stack, type)]), facts);

        Assert.That(plan.Outcomes.Select(outcome => outcome.Skipped), Is.EqualTo(new RefinementSkipReason?[] { reason }));
    }

    [Test]
    public void Should_AnswerRejectedBeforeAndNotDuplicate_When_ARejectedTextIsFiledTwice()
    {
        var facts = Filings.Facts(rejected: [new RejectedText(RefinementItemKind.CRITERION, "Old")]);

        var plan = RefinementRules.Plan(Filings.Of(criteria: ["Old", "Old"]), facts);

        Assert.That(
            plan.Outcomes.Select(outcome => outcome.Skipped),
            Is.EqualTo(new RefinementSkipReason?[] { RefinementSkipReason.REJECTED_BEFORE, RefinementSkipReason.REJECTED_BEFORE }));
    }

    [Test]
    public void Should_SupersedeAndStore_When_TheFilingAddsAnItem()
    {
        var plan = RefinementRules.Plan(Filings.Of(criteria: ["New"]), Filings.Facts());

        Assert.That((plan.Supersedes, plan.Stores), Is.EqualTo((true, true)));
    }

    [Test]
    public void Should_StoreAndKeepWhatWaits_When_TheFilingOnlyAsks()
    {
        var plan = RefinementRules.Plan(Filings.Of(questions: ["Which encoding?"]), Filings.Facts());

        Assert.That((plan.Supersedes, plan.Stores), Is.EqualTo((false, true)));
    }

    [Test]
    public void Should_StoreNothing_When_EveryItemIsSkippedAndNothingIsAsked()
    {
        var plan = RefinementRules.Plan(Filings.Of(criteria: ["Old"]), Filings.Facts(criteria: ["Old"]));

        Assert.That((plan.Supersedes, plan.Stores), Is.EqualTo((false, false)));
    }

    [Test]
    public void Should_LinkAnotherItemOfTheFiling_When_ItIsOfAnotherStackEvenIfNamedLater()
    {
        var plan = RefinementRules.Plan(
            Filings.Of(issues:
            [
                Filings.Issue("Screen", "Frontend", needs: ["store", "store"]),
                Filings.Issue("Store", "Backend", reference: "store"),
            ]),
            Filings.Facts());

        Assert.That(plan.Items[0].Needs, Is.EqualTo(new[] { new PlannedNeed(1, null) }));
    }

    [Test]
    public void Should_LinkAnExistingChildByItsOwnKey_When_ItIsOfAnotherStack()
    {
        var facts = Filings.Facts(children: [new LiveChild("PAY-3", "Endpoint", Filings.Backend)]);

        var plan = RefinementRules.Plan(Filings.Of(issues: [Filings.Issue("Screen", "Frontend", needs: ["pay-3"])]), facts);

        Assert.That(plan.Items[0].Needs, Is.EqualTo(new[] { new PlannedNeed(null, "PAY-3") }));
    }

    [TestCase("same", TestName = "Should_DropTheNeed_When_BothItemsAreOfOneStack")]
    [TestCase("skipped", TestName = "Should_DropTheNeed_When_TheOtherItemWasSkipped")]
    [TestCase("ghost", TestName = "Should_DropTheNeed_When_NothingHasThatName")]
    [TestCase("self", TestName = "Should_DropTheNeed_When_AnItemNeedsItself")]
    [TestCase("PAY-3", TestName = "Should_DropTheNeed_When_TheChildIsOfTheSameStack")]
    [TestCase("PAY-9", TestName = "Should_DropTheNeed_When_TheChildHasNoStack")]
    public void Should_DropANeedThatCannotBeLinked(string need)
    {
        var facts = Filings.Facts(children:
        [
            new LiveChild("PAY-3", "Endpoint", Filings.Frontend),
            new LiveChild("PAY-9", "Unsorted", null),
        ]);

        var plan = RefinementRules.Plan(
            Filings.Of(issues:
            [
                Filings.Issue("Screen", "Frontend", reference: "self", needs: [need]),
                Filings.Issue("Other", "Frontend", reference: "same"),
                Filings.Issue("Endpoint", "Backend", reference: "skipped"),
            ]),
            facts);

        Assert.That(plan.Items[0].Needs, Is.Empty);
    }

    [TestCase("PENDING", true)]
    [TestCase("ACCEPTED", true)]
    [TestCase("REJECTED", false)]
    [TestCase("SUPERSEDED", false)]
    public void Should_KeepANeedOfAnItem_Only_When_ThatItemCanStillBeAnIssue(string status, bool stands) =>
        Assert.That(RefinementRules.StillStands(Status(status)), Is.EqualTo(stands));

    [Test]
    public void Should_NotLink_When_TheNeedingSideHasNoStack() =>
        Assert.That(RefinementRules.NeedSurvives(null, Filings.Backend), Is.False);

    [TestCase("REJECTED", "PENDING", "REJECTED")]
    [TestCase("ACCEPTED", "PENDING", "ACCEPTED")]
    public void Should_RefuseNoDecision_When_EveryItemWaitsOrWasDecidedThatWay(string deciding, string first, string second) =>
        Assert.That(RefinementRules.Refusing([Status(first), Status(second)], Status(deciding)), Is.Null);

    [TestCase("PENDING", "SUPERSEDED", "SUPERSEDED")]
    [TestCase("ACCEPTED", "SUPERSEDED", "ACCEPTED")]
    public void Should_RefuseWithTheFirstItemThatStopsIt_When_Rejecting(string first, string second, string expected) =>
        Assert.That(
            RefinementRules.Refusing([Status(first), Status(second)], RefinementItemStatus.REJECTED),
            Is.EqualTo(Status(expected)));

    private static RefinementItemStatus Status(string name) => Enum.Parse<RefinementItemStatus>(name);
}
