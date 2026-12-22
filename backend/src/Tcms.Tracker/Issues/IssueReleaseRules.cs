using Tcms.Http.Contract;

namespace Tcms.Tracker.Issues;

/// <summary>
/// Plan 036's rules for an issue's stack, target release and "in the release". Pure: the caller reads the stack, its open release
/// and the issue's current release and hands them in. An epic is a type whose level is <c>EPIC</c>, decided by the caller.
/// </summary>
internal static class IssueReleaseRules
{
    public const string EpicHasNoStack = "epic-has-no-stack";
    public const string StackArchived = "stack-archived";
    public const string ReleaseNeedsStack = "release-needs-stack";
    public const string ReleaseNotOpen = "release-not-open";
    public const string ReleaseWrongStack = "release-wrong-stack";
    public const string ReleaseFrozen = "release-frozen";

    /// <summary>The stack the issue ends up in, which the caller reads facts for when it is not null.</summary>
    public static Guid? StackAfter(IssuePlacement current, StackChoice stack)
    {
        ArgumentNullException.ThrowIfNull(current);
        return stack.Sent ? stack.Id : current.StackId;
    }

    /// <summary>The edit: <paramref name="stack"/> and <paramref name="intent"/> are what the request said, null/unsaid being nothing.</summary>
    /// <param name="currentRelease">The release the issue targets now, or null for none.</param>
    /// <param name="target">Facts of <see cref="StackAfter"/>, required whenever the edit moves the stack or targets a release.</param>
    public static PlacementDecision Edit(
        bool isEpic,
        IssuePlacement current,
        ReleaseSlot? currentRelease,
        StackChoice stack,
        IssueReleaseIntent? intent,
        StackFacts? target)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (!stack.Sent && intent is null)
        {
            return new PlacementDecision.Placed(current);
        }

        if (isEpic)
        {
            return stack.Id is not null || intent == IssueReleaseIntent.TARGET
                ? Refuse(EpicHasNoStack, ReleaseRefusals.EpicDetail)
                : new PlacementDecision.Placed(current);
        }

        var next = StackAfter(current, stack);
        var stackChanged = next != current.StackId;
        if (IsFrozen(currentRelease) && (stackChanged || intent is not null))
        {
            return Frozen(currentRelease!);
        }

        if (next is not { } nextStack)
        {
            return intent == IssueReleaseIntent.TARGET
                ? Refuse(ReleaseNeedsStack, ReleaseRefusals.NeedsStackDetail)
                : new PlacementDecision.Placed(IssuePlacement.None);
        }

        var wantsRelease = intent == IssueReleaseIntent.TARGET
            || (stackChanged && current.ReleaseId is not null && intent != IssueReleaseIntent.NONE);
        if (!stackChanged && !wantsRelease)
        {
            return new PlacementDecision.Placed(intent == IssueReleaseIntent.NONE ? new IssuePlacement(nextStack, null, false) : current);
        }

        var facts = FactsOf(target, nextStack);
        if (facts.Archived)
        {
            return Refuse(StackArchived, ReleaseRefusals.ArchivedDetail);
        }

        if (intent == IssueReleaseIntent.NONE)
        {
            return new PlacementDecision.Placed(new IssuePlacement(nextStack, null, false));
        }

        return wantsRelease
            ? Target(facts, nextStack, current.Included)
            : new PlacementDecision.Placed(current with { StackId = nextStack });
    }

    /// <summary>Moves the work into its stack's open release, targeting it first when the issue has no release.</summary>
    public static PlacementDecision Include(bool isEpic, IssuePlacement current, ReleaseSlot? currentRelease, StackFacts? stack)
    {
        ArgumentNullException.ThrowIfNull(current);
        if (isEpic)
        {
            return Refuse(EpicHasNoStack, ReleaseRefusals.EpicDetail);
        }

        if (current.StackId is not { } stackId)
        {
            return Refuse(ReleaseNeedsStack, ReleaseRefusals.NeedsStackDetail);
        }

        if (IsFrozen(currentRelease))
        {
            return Frozen(currentRelease!);
        }

        if (current.ReleaseId is not null)
        {
            return new PlacementDecision.Placed(current with { Included = true });
        }

        var facts = FactsOf(stack, stackId);
        return facts.Archived ? Refuse(StackArchived, ReleaseRefusals.ArchivedDetail) : Target(facts, stackId, included: true);
    }

    /// <summary>Takes the work out of the release but keeps the target; nothing to do for an issue with no release.</summary>
    public static PlacementDecision Exclude(IssuePlacement current, ReleaseSlot? currentRelease)
    {
        ArgumentNullException.ThrowIfNull(current);
        return IsFrozen(currentRelease) ? Frozen(currentRelease!) : new PlacementDecision.Placed(current with { Included = false });
    }

    /// <summary>Why the issue may not be deleted: a cut or closed release's list does not change (plan 041). Null when it may.</summary>
    public static PlacementDecision.Refused? DeleteRefusal(ReleaseSlot? currentRelease) =>
        IsFrozen(currentRelease)
            ? new(ReleaseFrozen, ReleaseRefusals.UndeletableDetail(currentRelease!.Version, currentRelease.Status))
            : null;

    private static PlacementDecision Target(StackFacts facts, Guid stackId, bool included)
    {
        if (facts.OpenRelease is not { Status: ReleaseStatus.OPEN } open)
        {
            return Refuse(ReleaseNotOpen, ReleaseRefusals.NotOpenDetail);
        }

        return open.StackId == stackId
            ? new PlacementDecision.Placed(new IssuePlacement(stackId, open.Id, included))
            : Refuse(ReleaseWrongStack, ReleaseRefusals.WrongStackDetail);
    }

    internal static bool IsFrozen(ReleaseSlot? release) => release is { Status: ReleaseStatus.CUT or ReleaseStatus.CLOSED };

    private static StackFacts FactsOf(StackFacts? facts, Guid stackId) =>
        facts is not null && facts.Id == stackId
            ? facts
            : throw new ArgumentException($"The facts of stack {stackId} are required for this change.", nameof(facts));

    private static PlacementDecision.Refused Frozen(ReleaseSlot release) =>
        new(ReleaseFrozen, ReleaseRefusals.FrozenDetail(release.Version, release.Status));

    private static PlacementDecision.Refused Refuse(string type, string detail) => new(type, detail);
}

/// <summary>The sentences of the refusals, one place so a reader of a response and of the rules sees the same words.</summary>
internal static class ReleaseRefusals
{
    public const string EpicDetail =
        "An epic spans stacks, so it carries neither a stack nor a release. Put the stack and the release on its stories and tasks.";

    public const string NeedsStackDetail =
        "A release belongs to a stack, so an issue needs a stack before it can target or enter one. Choose its stack first.";

    public const string ArchivedDetail =
        "That stack is archived, so nothing new is placed in it. Unarchive it in Settings → Stacks, or choose an active stack.";

    public const string NotOpenDetail = "That stack has no open release to target.";

    public const string WrongStackDetail = "That release belongs to another stack, and an issue targets only its own stack's open release.";

    public static string UndeletableDetail(string version, ReleaseStatus status) =>
        $"This issue is in release {version}, which is {(status == ReleaseStatus.CUT ? "cut" : "closed")}. It cannot be deleted: "
        + "what was cut is what testers and CI were told.";

    public static string FrozenDetail(string version, ReleaseStatus status) =>
        $"This issue is in release {version}, which is {(status == ReleaseStatus.CUT ? "cut" : "closed")}. Its stack and release no "
        + "longer change: what was cut is what testers and CI were told.";
}
