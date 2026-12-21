using Tcms.Http.Contract;
using Tcms.Project;

namespace Tcms.Tracker.PullRequests;

/// <summary>What a pull request's link to an issue said before or after a delivery: its state, and whether it delivers the issue.</summary>
internal sealed record LinkSeen(PullRequestState State, bool Delivers);

/// <summary>Another link of the same issue, as the rules weigh it.</summary>
internal sealed record Sibling(PullRequestState State, bool Delivers, bool FromFork, bool MergeHeld);

/// <summary>Where the issue stands: the role and kind of its status.</summary>
internal sealed record IssueStanding(IssueStatusRole? Role, IssueStatusKind Kind);

/// <summary>The change of a delivering link that a delivery made. <see cref="None"/> is a repeat, a push or an edit that changed no reference.</summary>
internal enum LinkStep
{
    None,
    Opened,
    OpenedAsDraft,
    ConvertedToDraft,
    Closed,
    Removed,
    Merged,
}

internal enum EffectKind
{
    Nothing,
    ToReview,
    ToWorking,
    Complete,
    Hold,
}

/// <summary>What a link's change does to its issue; <see cref="ClearsMark"/> is true when a delivering link opened, which ends a wait.</summary>
internal sealed record PullRequestEffect(EffectKind Kind, bool ClearsMark = false);

internal enum CompleteAction
{
    Nothing,
    MoveToDone,
    IncludeInRelease,
    Wait,
}

/// <summary>What the issue and its project say when a merge asks to finish it.</summary>
/// <param name="InRelease">The issue's work is in the release it targets.</param>
/// <param name="ReleaseStatus">The state of the release the issue targets, or null for none.</param>
/// <param name="StackId">The issue's own stack.</param>
/// <param name="RepositoryStackId">The stack set on the repository the pull request came from.</param>
/// <param name="ActiveStackIds">The project's stacks that are not archived.</param>
/// <param name="MoveAllowed">The workflow lists the move from the issue's status to the <c>DONE</c> role.</param>
/// <param name="NeedsSecondPerson">Review to close is on, the author may not approve their own work, and the issue has an assignee.</param>
internal sealed record CompleteFacts(
    IssueStatusRole? Role,
    IssueStatusKind Kind,
    bool InRelease,
    ReleaseStatus? ReleaseStatus,
    Guid? StackId,
    Guid? RepositoryStackId,
    IReadOnlyCollection<Guid> ActiveStackIds,
    bool MoveAllowed,
    bool NeedsSecondPerson);

/// <summary>What finishing the issue came to: nothing, a move, an include for an issue already in <c>DONE</c>, or a wait, and the stack to set first.</summary>
internal sealed record CompleteDecision(CompleteAction Action, Guid? SetStack, MergeWaitingReason? Reason = null);

/// <summary>
/// Plan 038 §2, pure: what a change to a delivering pull request does to the issue it names, and the five rules that finish the issue
/// when a merge says so. The handler reads the facts and applies the answer.
/// </summary>
internal static class PullRequestRules
{
    /// <summary>
    /// The change a delivery made to one link. Only a delivering link counts: a new one, a new state, one removed (or no longer delivering).
    /// An open or draft link from a fork moves nothing; a fork's merge counts. A link first seen already closed was never counted, so its
    /// closing changes nothing, and a closed link taken out had its effect when it closed.
    /// </summary>
    public static LinkStep StepOf(LinkSeen? before, LinkSeen? after, bool fromFork)
    {
        PullRequestState? was = before is { Delivers: true } ? before.State : null;
        PullRequestState? now = after is { Delivers: true } ? after.State : null;
        if (was == now)
        {
            return LinkStep.None;
        }

        var step = now switch
        {
            null => was is PullRequestState.OPEN or PullRequestState.DRAFT ? LinkStep.Removed : LinkStep.None,
            PullRequestState.OPEN => LinkStep.Opened,
            PullRequestState.DRAFT => was == PullRequestState.OPEN ? LinkStep.ConvertedToDraft : LinkStep.OpenedAsDraft,
            PullRequestState.CLOSED => was is PullRequestState.OPEN or PullRequestState.DRAFT ? LinkStep.Closed : LinkStep.None,
            _ => LinkStep.Merged,
        };
        return fromFork && step != LinkStep.Merged ? LinkStep.None : step;
    }

    /// <summary>The effect of <paramref name="step"/> on the issue, over its <paramref name="others"/> links (the changing one is not among them).</summary>
    public static PullRequestEffect Effect(
        LinkStep step, bool intoDefaultBranch, IReadOnlyList<Sibling> others, IssueStanding standing)
    {
        ArgumentNullException.ThrowIfNull(others);
        ArgumentNullException.ThrowIfNull(standing);
        var ready = others.Any(IsReady);
        var openOrDraft = others.Any(IsOpenOrDraft);
        var held = others.Any(other => other.MergeHeld);
        return step switch
        {
            LinkStep.Opened => new PullRequestEffect(
                standing.Kind != IssueStatusKind.DONE && standing.Role != IssueStatusRole.IN_REVIEW ? EffectKind.ToReview : EffectKind.Nothing,
                ClearsMark: true),
            LinkStep.OpenedAsDraft => new PullRequestEffect(
                standing.Kind == IssueStatusKind.NOT_STARTED && standing.Role != IssueStatusRole.WORKING ? EffectKind.ToWorking : EffectKind.Nothing,
                ClearsMark: true),
            LinkStep.ConvertedToDraft => new PullRequestEffect(
                standing.Role == IssueStatusRole.IN_REVIEW && !ready ? EffectKind.ToWorking : EffectKind.Nothing),
            LinkStep.Closed or LinkStep.Removed => new PullRequestEffect(Closing(ready, held, openOrDraft, standing)),
            LinkStep.Merged => new PullRequestEffect(Merging(intoDefaultBranch, held, openOrDraft)),
            _ => new PullRequestEffect(EffectKind.Nothing),
        };
    }

    /// <summary>Whether review to close withholds Done from the issue's assignee: it is on, the author may not approve their own work, and somebody is assigned.</summary>
    public static bool NeedsSecondPerson(ReviewSettings policy, bool assigned)
    {
        ArgumentNullException.ThrowIfNull(policy);
        return assigned && policy.ReviewEnabledIssue && !policy.AuthorMayApproveOwnWork;
    }

    /// <summary>The five rules of <b>Complete</b>, in order.</summary>
    public static CompleteDecision Complete(CompleteFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var alreadyDone = facts.Role == IssueStatusRole.DONE;
        if ((facts.Kind == IssueStatusKind.DONE && !alreadyDone) || (alreadyDone && facts.InRelease))
        {
            return new CompleteDecision(CompleteAction.Nothing, null);
        }

        var stack = facts.StackId ?? StackFor(facts);
        var set = facts.StackId is null ? stack : null;
        if (!alreadyDone && !facts.MoveAllowed)
        {
            return Wait(MergeWaitingReason.MOVE_NOT_ALLOWED, set);
        }

        if (!alreadyDone && facts.NeedsSecondPerson)
        {
            return Wait(MergeWaitingReason.NEEDS_SECOND_PERSON, set);
        }

        if (facts.ReleaseStatus is ReleaseStatus.CUT or ReleaseStatus.CLOSED)
        {
            return new CompleteDecision(alreadyDone ? CompleteAction.Nothing : CompleteAction.MoveToDone, set);
        }

        var archived = facts.StackId is { } own && !facts.ActiveStackIds.Contains(own);
        var untagged = stack is null && facts.ActiveStackIds.Count > 0;
        if (archived || untagged)
        {
            return Wait(MergeWaitingReason.NEEDS_STACK, set);
        }

        return new CompleteDecision(alreadyDone ? CompleteAction.IncludeInRelease : CompleteAction.MoveToDone, set);
    }

    private static EffectKind Closing(bool ready, bool held, bool openOrDraft, IssueStanding standing)
    {
        if (ready)
        {
            return EffectKind.Nothing;
        }

        if (held && !openOrDraft)
        {
            return EffectKind.Complete;
        }

        return standing.Role == IssueStatusRole.IN_REVIEW ? EffectKind.ToWorking : EffectKind.Nothing;
    }

    private static EffectKind Merging(bool intoDefaultBranch, bool held, bool openOrDraft)
    {
        if (intoDefaultBranch)
        {
            return openOrDraft ? EffectKind.Hold : EffectKind.Complete;
        }

        return held && !openOrDraft ? EffectKind.Complete : EffectKind.Nothing;
    }

    private static Guid? StackFor(CompleteFacts facts)
    {
        if (facts.RepositoryStackId is { } repository && facts.ActiveStackIds.Contains(repository))
        {
            return repository;
        }

        return facts.ActiveStackIds.Count == 1 ? facts.ActiveStackIds.Single() : null;
    }

    private static CompleteDecision Wait(MergeWaitingReason reason, Guid? set) => new(CompleteAction.Wait, set, reason);

    private static bool IsReady(Sibling link) => link is { Delivers: true, State: PullRequestState.OPEN, FromFork: false };

    private static bool IsOpenOrDraft(Sibling link) =>
        link is { Delivers: true, State: PullRequestState.OPEN or PullRequestState.DRAFT, FromFork: false };
}
