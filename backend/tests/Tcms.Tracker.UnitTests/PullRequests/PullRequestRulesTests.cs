using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tracker.PullRequests;

namespace Tcms.Tracker.UnitTests.PullRequests;

/// <summary>Plan 038 §2, row for row: what a delivery changed on a link, what that does to the issue, and the five rules of Complete.</summary>
[TestFixture]
public sealed class PullRequestRulesTests
{
    private static readonly Guid Main = new("38000000-0000-4000-8000-000000000001");
    private static readonly Guid Other = new("38000000-0000-4000-8000-000000000002");

    [TestCase(null, null, false, "None")]
    [TestCase(null, "OPEN", false, "Opened")]
    [TestCase("CLOSED", "OPEN", false, "Opened")]
    [TestCase("DRAFT", "OPEN", false, "Opened")]
    [TestCase("OPEN", "OPEN", false, "None")]
    [TestCase(null, "DRAFT", false, "OpenedAsDraft")]
    [TestCase("CLOSED", "DRAFT", false, "OpenedAsDraft")]
    [TestCase("OPEN", "DRAFT", false, "ConvertedToDraft")]
    [TestCase("OPEN", "CLOSED", false, "Closed")]
    [TestCase("DRAFT", "CLOSED", false, "Closed")]
    [TestCase(null, "CLOSED", false, "None")]
    [TestCase("MERGED", "CLOSED", false, "None")]
    [TestCase("OPEN", "MERGED", false, "Merged")]
    [TestCase(null, "MERGED", false, "Merged")]
    [TestCase("MERGED", "MERGED", false, "None")]
    [TestCase("OPEN", null, false, "Removed")]
    [TestCase("DRAFT", null, false, "Removed")]
    [TestCase("CLOSED", null, false, "None")]
    [TestCase("MERGED", null, false, "None")]
    [TestCase("OPEN", "CLOSED", true, "None")]
    [TestCase(null, "OPEN", true, "None")]
    [TestCase("OPEN", null, true, "None")]
    [TestCase("OPEN", "MERGED", true, "Merged")]
    public void Should_NameTheChangeOfTheDeliveringLink_When_TheStateMoves(string? was, string? now, bool fork, string expected) =>
        Assert.That(PullRequestRules.StepOf(Seen(was, true), Seen(now, true), fork).ToString(), Is.EqualTo(expected));

    [Test]
    public void Should_CountALinkThatStoppedDelivering_AsRemoved() =>
        Assert.That(PullRequestRules.StepOf(new LinkSeen(PullRequestState.OPEN, true), new LinkSeen(PullRequestState.OPEN, false), false), Is.EqualTo(LinkStep.Removed));

    [Test]
    public void Should_CountALinkThatStartedDelivering_AsNew() =>
        Assert.That(PullRequestRules.StepOf(new LinkSeen(PullRequestState.OPEN, false), new LinkSeen(PullRequestState.OPEN, true), false), Is.EqualTo(LinkStep.Opened));

    [TestCase("To do", "TO_DO", "NOT_STARTED", "ToReview", true)]
    [TestCase("Working", "WORKING", "IN_PROGRESS", "ToReview", true)]
    [TestCase("In review", "IN_REVIEW", "IN_PROGRESS", "Nothing", true)]
    [TestCase("Done", "DONE", "DONE", "Nothing", true)]
    [TestCase("Won't do", "", "DONE", "Nothing", true)]
    public void Should_MoveToReviewUnlessDone_When_ALinkOpens(string name, string role, string kind, string expected, bool clears)
    {
        var effect = PullRequestRules.Effect(LinkStep.Opened, true, [], Standing(role, kind));

        Assert.Multiple(() =>
        {
            Assert.That(effect.Kind.ToString(), Is.EqualTo(expected), name);
            Assert.That(effect.ClearsMark, Is.EqualTo(clears), name);
        });
    }

    [TestCase("TO_DO", "NOT_STARTED", "ToWorking")]
    [TestCase("", "NOT_STARTED", "ToWorking")]
    [TestCase("WORKING", "IN_PROGRESS", "Nothing")]
    [TestCase("WORKING", "NOT_STARTED", "Nothing")]
    [TestCase("IN_REVIEW", "IN_PROGRESS", "Nothing")]
    [TestCase("DONE", "DONE", "Nothing")]
    public void Should_MoveToWorkingOnlyFromNotStarted_When_ADraftOpens(string role, string kind, string expected)
    {
        var effect = PullRequestRules.Effect(LinkStep.OpenedAsDraft, true, [], Standing(role, kind));

        Assert.Multiple(() =>
        {
            Assert.That(effect.Kind.ToString(), Is.EqualTo(expected));
            Assert.That(effect.ClearsMark, Is.True);
        });
    }

    [TestCase("IN_REVIEW", "", "ToWorking")]
    [TestCase("IN_REVIEW", "OPEN", "Nothing")]
    [TestCase("IN_REVIEW", "OPEN-FORK", "ToWorking")]
    [TestCase("IN_REVIEW", "DRAFT", "ToWorking")]
    [TestCase("IN_REVIEW", "MERGED-HELD", "ToWorking")]
    [TestCase("WORKING", "", "Nothing")]
    [TestCase("DONE", "", "Nothing")]
    public void Should_ReturnToWorkingUnlessAnotherIsReady_When_ALinkBecomesADraft(string role, string others, string expected)
    {
        var effect = PullRequestRules.Effect(LinkStep.ConvertedToDraft, true, Siblings(others), Standing(role, "IN_PROGRESS"));

        Assert.Multiple(() =>
        {
            Assert.That(effect.Kind.ToString(), Is.EqualTo(expected));
            Assert.That(effect.ClearsMark, Is.False);
        });
    }

    [TestCase("Closed", "IN_REVIEW", "", "ToWorking")]
    [TestCase("Removed", "IN_REVIEW", "", "ToWorking")]
    [TestCase("Closed", "WORKING", "", "Nothing")]
    [TestCase("Closed", "DONE", "", "Nothing")]
    [TestCase("Closed", "IN_REVIEW", "OPEN", "Nothing")]
    [TestCase("Closed", "IN_REVIEW", "OPEN,MERGED-HELD", "Nothing")]
    [TestCase("Closed", "IN_REVIEW", "OPEN-FORK", "ToWorking")]
    [TestCase("Closed", "IN_REVIEW", "DRAFT", "ToWorking")]
    [TestCase("Closed", "IN_REVIEW", "MERGED", "ToWorking")]
    [TestCase("Closed", "IN_REVIEW", "MERGED-HELD", "Complete")]
    [TestCase("Closed", "WORKING", "MERGED-HELD", "Complete")]
    [TestCase("Removed", "DONE", "MERGED-HELD", "Complete")]
    [TestCase("Closed", "IN_REVIEW", "MERGED-HELD,DRAFT", "ToWorking")]
    [TestCase("Closed", "IN_REVIEW", "MERGED-HELD,OPEN-FORK", "Complete")]
    public void Should_CompleteOrReturnOrLeave_When_ALinkIsClosedOrRemoved(string step, string role, string others, string expected) =>
        Assert.That(
            PullRequestRules.Effect(Enum.Parse<LinkStep>(step), true, Siblings(others), Standing(role, "IN_PROGRESS")).Kind.ToString(),
            Is.EqualTo(expected));

    [TestCase(true, "", "Complete")]
    [TestCase(true, "OPEN", "Hold")]
    [TestCase(true, "DRAFT", "Hold")]
    [TestCase(true, "OPEN-FORK", "Complete")]
    [TestCase(true, "MERGED", "Complete")]
    [TestCase(true, "MERGED-HELD", "Complete")]
    [TestCase(true, "CLOSED", "Complete")]
    [TestCase(false, "", "Nothing")]
    [TestCase(false, "OPEN", "Nothing")]
    [TestCase(false, "MERGED-HELD", "Complete")]
    [TestCase(false, "MERGED-HELD,OPEN", "Nothing")]
    [TestCase(false, "MERGED-HELD,DRAFT", "Nothing")]
    [TestCase(false, "MERGED-HELD,OPEN-FORK", "Complete")]
    public void Should_HoldOrCompleteOrLeave_When_ALinkIsMerged(bool intoDefault, string others, string expected) =>
        Assert.That(
            PullRequestRules.Effect(LinkStep.Merged, intoDefault, Siblings(others), Standing("IN_REVIEW", "IN_PROGRESS")).Kind.ToString(),
            Is.EqualTo(expected));

    [Test]
    public void Should_AskForNothing_When_NothingChanged() =>
        Assert.That(PullRequestRules.Effect(LinkStep.None, true, [], Standing("IN_REVIEW", "IN_PROGRESS")).Kind, Is.EqualTo(EffectKind.Nothing));

    [Test]
    public void Should_NotCountAMentionAsReady_When_ItIsOpen() =>
        Assert.That(
            PullRequestRules.Effect(
                LinkStep.Closed, true, [new Sibling(PullRequestState.OPEN, false, false, false)], Standing("IN_REVIEW", "IN_PROGRESS")).Kind,
            Is.EqualTo(EffectKind.ToWorking));

    [TestCase(true, false, true, true)]
    [TestCase(true, true, true, false)]
    [TestCase(false, false, true, false)]
    [TestCase(true, false, false, false)]
    public void Should_WantASecondPerson_When_ReviewIsOnTheAuthorMayNotApproveAndSomebodyIsAssigned(
        bool reviewOn, bool authorMay, bool assigned, bool expected) =>
        Assert.That(PullRequestRules.NeedsSecondPerson(Policy(reviewOn, authorMay), assigned), Is.EqualTo(expected));

    [Test]
    public void Should_LeaveAnIssueInAnotherDoneStatusAlone_When_ItIsFinished() =>
        Assert.That(PullRequestRules.Complete(Facts(role: null, kind: IssueStatusKind.DONE)).Action, Is.EqualTo(CompleteAction.Nothing));

    [Test]
    public void Should_LeaveAnIssueDoneInItsRelease_When_ItIsFinished() =>
        Assert.That(
            PullRequestRules.Complete(Facts(role: IssueStatusRole.DONE, kind: IssueStatusKind.DONE, inRelease: true, stack: Main)).Action,
            Is.EqualTo(CompleteAction.Nothing));

    [Test]
    public void Should_UseTheIssuesOwnStackOverTheRepositorys_When_BothAreActive()
    {
        var decision = PullRequestRules.Complete(Facts(stack: Main, repositoryStack: Other, active: [Main, Other]));

        Assert.Multiple(() =>
        {
            Assert.That(decision.Action, Is.EqualTo(CompleteAction.MoveToDone));
            Assert.That(decision.SetStack, Is.Null);
        });
    }

    [Test]
    public void Should_SetTheRepositorysStack_When_TheIssueHasNone()
    {
        var decision = PullRequestRules.Complete(Facts(repositoryStack: Other, active: [Main, Other]));

        Assert.Multiple(() =>
        {
            Assert.That(decision.Action, Is.EqualTo(CompleteAction.MoveToDone));
            Assert.That(decision.SetStack, Is.EqualTo(Other));
        });
    }

    [Test]
    public void Should_SetTheOnlyActiveStack_When_TheRepositorysIsArchived()
    {
        var decision = PullRequestRules.Complete(Facts(repositoryStack: Other, active: [Main]));

        Assert.Multiple(() =>
        {
            Assert.That(decision.Action, Is.EqualTo(CompleteAction.MoveToDone));
            Assert.That(decision.SetStack, Is.EqualTo(Main));
        });
    }

    [Test]
    public void Should_SetTheOnlyActiveStack_When_TheRepositoryNamesNone()
    {
        var decision = PullRequestRules.Complete(Facts(active: [Main]));

        Assert.That(decision.SetStack, Is.EqualTo(Main));
    }

    [Test]
    public void Should_WaitForAStack_When_SeveralAreActiveAndNoneIsNamed()
    {
        var decision = PullRequestRules.Complete(Facts(active: [Main, Other]));

        Assert.Multiple(() =>
        {
            Assert.That(decision.Action, Is.EqualTo(CompleteAction.Wait));
            Assert.That(decision.Reason, Is.EqualTo(MergeWaitingReason.NEEDS_STACK));
            Assert.That(decision.SetStack, Is.Null);
        });
    }

    [Test]
    public void Should_WaitForAStack_When_TheIssuesOwnStackIsArchived()
    {
        var decision = PullRequestRules.Complete(Facts(stack: Other, repositoryStack: Main, active: [Main]));

        Assert.Multiple(() =>
        {
            Assert.That(decision.Reason, Is.EqualTo(MergeWaitingReason.NEEDS_STACK));
            Assert.That(decision.SetStack, Is.Null);
        });
    }

    [Test]
    public void Should_MoveWithNoRelease_When_TheProjectHasNoActiveStack() =>
        Assert.Multiple(() =>
        {
            var decision = PullRequestRules.Complete(Facts(active: []));
            Assert.That(decision.Action, Is.EqualTo(CompleteAction.MoveToDone));
            Assert.That(decision.SetStack, Is.Null);
        });

    [Test]
    public void Should_WaitForAMove_BeforeAskingForASecondPerson()
    {
        var decision = PullRequestRules.Complete(Facts(active: [Main], moveAllowed: false, needsSecondPerson: true));

        Assert.Multiple(() =>
        {
            Assert.That(decision.Reason, Is.EqualTo(MergeWaitingReason.MOVE_NOT_ALLOWED));
            Assert.That(decision.SetStack, Is.EqualTo(Main), "a stack found for an untagged issue is set even when the cell waits");
        });
    }

    [Test]
    public void Should_WaitForASecondPerson_BeforeLookingAtTheStack() =>
        Assert.That(
            PullRequestRules.Complete(Facts(active: [Main, Other], needsSecondPerson: true)).Reason,
            Is.EqualTo(MergeWaitingReason.NEEDS_SECOND_PERSON));

    [Test]
    public void Should_MoveInTheSameRelease_When_ItIsCut() =>
        Assert.That(
            PullRequestRules.Complete(Facts(stack: Main, release: ReleaseStatus.CUT, active: [Main])).Action,
            Is.EqualTo(CompleteAction.MoveToDone));

    [Test]
    public void Should_MoveInTheSameRelease_When_ItIsClosedEvenIfItsStackIsArchived() =>
        Assert.That(
            PullRequestRules.Complete(Facts(stack: Main, release: ReleaseStatus.CLOSED, active: [])).Action,
            Is.EqualTo(CompleteAction.MoveToDone));

    [Test]
    public void Should_StillAskForASecondPerson_When_ItIsInACutRelease() =>
        Assert.That(
            PullRequestRules.Complete(Facts(stack: Main, release: ReleaseStatus.CUT, active: [Main], needsSecondPerson: true)).Reason,
            Is.EqualTo(MergeWaitingReason.NEEDS_SECOND_PERSON));

    [Test]
    public void Should_JoinTheRelease_When_TheIssueIsDoneWithoutOne() =>
        Assert.That(
            PullRequestRules.Complete(Facts(role: IssueStatusRole.DONE, kind: IssueStatusKind.DONE, stack: Main, active: [Main], moveAllowed: false, needsSecondPerson: true)).Action,
            Is.EqualTo(CompleteAction.IncludeInRelease));

    [Test]
    public void Should_WaitForAStack_When_TheIssueIsDoneWithoutOneAndSeveralStacksAreActive() =>
        Assert.That(
            PullRequestRules.Complete(Facts(role: IssueStatusRole.DONE, kind: IssueStatusKind.DONE, active: [Main, Other])).Reason,
            Is.EqualTo(MergeWaitingReason.NEEDS_STACK));

    [Test]
    public void Should_DoNothing_When_TheIssueIsDoneAndItsReleaseIsFrozen() =>
        Assert.That(
            PullRequestRules.Complete(Facts(role: IssueStatusRole.DONE, kind: IssueStatusKind.DONE, stack: Main, release: ReleaseStatus.CUT, active: [Main])).Action,
            Is.EqualTo(CompleteAction.Nothing));

    private static LinkSeen? Seen(string? state, bool delivers) =>
        state is null ? null : new LinkSeen(Enum.Parse<PullRequestState>(state), delivers);

    private static IssueStanding Standing(string role, string kind) =>
        new(role.Length == 0 ? null : Enum.Parse<IssueStatusRole>(role), Enum.Parse<IssueStatusKind>(kind));

    private static IReadOnlyList<Sibling> Siblings(string codes) =>
        codes.Length == 0
            ? []
            : codes.Split(',').Select(code => code switch
            {
                "OPEN" => new Sibling(PullRequestState.OPEN, true, false, false),
                "OPEN-FORK" => new Sibling(PullRequestState.OPEN, true, true, false),
                "DRAFT" => new Sibling(PullRequestState.DRAFT, true, false, false),
                "CLOSED" => new Sibling(PullRequestState.CLOSED, true, false, false),
                "MERGED" => new Sibling(PullRequestState.MERGED, true, false, false),
                "MERGED-HELD" => new Sibling(PullRequestState.MERGED, true, false, true),
                _ => throw new ArgumentOutOfRangeException(nameof(codes), code, "No such sibling."),
            }).ToList();

    private static ReviewSettings Policy(bool reviewOn, bool authorMay) =>
        new(false, false, false, false, 1, authorMay, "KEEP", false, reviewOn);

    private static CompleteFacts Facts(
        IssueStatusRole? role = IssueStatusRole.IN_REVIEW,
        IssueStatusKind kind = IssueStatusKind.IN_PROGRESS,
        bool inRelease = false,
        ReleaseStatus? release = null,
        Guid? stack = null,
        Guid? repositoryStack = null,
        Guid[]? active = null,
        bool moveAllowed = true,
        bool needsSecondPerson = false) =>
        new(role, kind, inRelease, release, stack, repositoryStack, active ?? [Main], moveAllowed, needsSecondPerson);
}
