using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>Where one end of a need stands, as far as a cut asks.</summary>
/// <param name="ReleaseId">The release its work is in; null exactly when <paramref name="Stage"/> is <c>NOT_IN_RELEASE</c>.</param>
internal sealed record NeedSide(Guid IssueId, Guid? ParentId, Guid? ReleaseId, NeedStage Stage);

/// <summary>The rules of one issue needing another (plan 042 §2). Pure.</summary>
internal static class NeedCheck
{
    /// <summary>Its release's status once the work is in one; an issue that only targets a release is in none.</summary>
    /// <param name="release">The status of the issue's release, or null for none.</param>
    /// <param name="included">Whether the issue's work is in that release.</param>
    public static NeedStage StageOf(ReleaseStatus? release, bool included) =>
        !included
            ? NeedStage.NOT_IN_RELEASE
            : release switch
            {
                ReleaseStatus.OPEN => NeedStage.OPEN,
                ReleaseStatus.CUT => NeedStage.CUT,
                ReleaseStatus.CLOSED => NeedStage.CLOSED,
                _ => NeedStage.NOT_IN_RELEASE,
            };

    /// <summary>
    /// Whether the needed issue has not got as far as the needing one. It has to be in a release at least, so two issues in none
    /// are behind too.
    /// </summary>
    public static bool Behind(NeedStage needing, NeedStage needed) =>
        needed < (needing > NeedStage.OPEN ? needing : NeedStage.OPEN);

    /// <summary>Whether cutting <paramref name="cutting"/> sends the needing issue to testing and leaves what it needs behind.</summary>
    /// <param name="cutting">The releases being cut.</param>
    /// <param name="held">The ids of the issues held back from them.</param>
    public static bool Unmet(NeedSide needing, NeedSide needed, IReadOnlySet<Guid> cutting, IReadOnlySet<Guid> held)
    {
        ArgumentNullException.ThrowIfNull(needing);
        ArgumentNullException.ThrowIfNull(needed);
        ArgumentNullException.ThrowIfNull(cutting);
        ArgumentNullException.ThrowIfNull(held);
        return IsGoing(needing, cutting, held) && !IsGoing(needed, cutting, held) && needed.Stage < NeedStage.CUT;
    }

    /// <summary>In one of the releases being cut and not held back, itself or with its story.</summary>
    private static bool IsGoing(NeedSide side, IReadOnlySet<Guid> cutting, IReadOnlySet<Guid> held) =>
        side.ReleaseId is { } release
        && cutting.Contains(release)
        && CutRules.MoveOf(side.IssueId, side.ParentId, included: true, held) == CutMove.Stays;
}
