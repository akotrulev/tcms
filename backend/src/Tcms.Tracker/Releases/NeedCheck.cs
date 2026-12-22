using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>Where one end of a need stands, as far as a cut asks.</summary>
/// <param name="ReleaseId">The release its work is in; null exactly when <paramref name="Stage"/> is <c>NOT_IN_RELEASE</c>.</param>
/// <param name="Failed">Whether its newest verdict in that release is a failure.</param>
internal sealed record NeedSide(Guid IssueId, Guid? ParentId, Guid? ReleaseId, NeedStage Stage, bool Failed);

/// <summary>The rules of one issue needing another (plan 042 §2, plan 043 §2). Pure.</summary>
internal static class NeedCheck
{
    /// <summary>
    /// Its release's status once the work is in one, a cut release marked as in production being a stage of its own; an issue
    /// that only targets a release is in none.
    /// </summary>
    /// <param name="release">The status of the issue's release, or null for none.</param>
    /// <param name="included">Whether the issue's work is in that release.</param>
    /// <param name="inProduction">Whether that release has been marked as in production.</param>
    public static NeedStage StageOf(ReleaseStatus? release, bool included, bool inProduction) =>
        !included
            ? NeedStage.NOT_IN_RELEASE
            : release switch
            {
                ReleaseStatus.OPEN => NeedStage.OPEN,
                ReleaseStatus.CUT => inProduction ? NeedStage.PRODUCTION : NeedStage.CUT,
                ReleaseStatus.CLOSED => NeedStage.CLOSED,
                _ => NeedStage.NOT_IN_RELEASE,
            };

    /// <summary>
    /// Whether the needed issue has failed or has not got as far as the needing one. It has to be in a release at least, so two
    /// issues in none are behind too.
    /// </summary>
    public static bool Behind(NeedStage needing, NeedStage needed, bool neededFailed) =>
        neededFailed || needed < (needing > NeedStage.OPEN ? needing : NeedStage.OPEN);

    /// <summary>Whether cutting <paramref name="cutting"/> sends the needing issue to testing and leaves what it needs behind.</summary>
    /// <param name="cutting">The releases being cut.</param>
    /// <param name="held">The ids of the issues held back from them.</param>
    public static bool Unmet(NeedSide needing, NeedSide needed, IReadOnlySet<Guid> cutting, IReadOnlySet<Guid> held)
    {
        ArgumentNullException.ThrowIfNull(needing);
        ArgumentNullException.ThrowIfNull(needed);
        ArgumentNullException.ThrowIfNull(cutting);
        ArgumentNullException.ThrowIfNull(held);
        return IsGoing(needing, cutting, held)
            && !IsGoing(needed, cutting, held)
            && (needed.Failed || needed.Stage < NeedStage.CUT);
    }

    /// <summary>
    /// Whether taking <paramref name="taking"/> to <paramref name="step"/>, the production mark or the close, goes on without
    /// what the needing issue needs: the needed one has failed, or it takes no part in the step and has not got that far.
    /// </summary>
    /// <param name="taking">The releases taking the step.</param>
    public static bool UnmetAtStep(NeedSide needing, NeedSide needed, IReadOnlySet<Guid> taking, NeedStage step)
    {
        ArgumentNullException.ThrowIfNull(needing);
        ArgumentNullException.ThrowIfNull(needed);
        ArgumentNullException.ThrowIfNull(taking);
        return IsIn(needing, taking) && (needed.Failed || (!IsIn(needed, taking) && needed.Stage < step));
    }

    private static bool IsIn(NeedSide side, IReadOnlySet<Guid> releases) =>
        side.ReleaseId is { } release && releases.Contains(release);

    /// <summary>In one of the releases being cut and not held back, itself or with its story.</summary>
    private static bool IsGoing(NeedSide side, IReadOnlySet<Guid> cutting, IReadOnlySet<Guid> held) =>
        IsIn(side, cutting)
        && CutRules.MoveOf(side.IssueId, side.ParentId, included: true, held) == CutMove.Stays;
}
