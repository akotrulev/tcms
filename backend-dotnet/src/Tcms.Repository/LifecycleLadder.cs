using Tcms.Http.Contract;
using Tcms.Project;

namespace Tcms.Repository;

/// <summary>
/// §6g's status ladder, shared by the suite and the case: which moves exist, and which permission a move costs. The Java
/// <c>LifecycleLadder</c>, a pure function of two statuses.
/// </summary>
/// <remarks>
/// The permission is read from <em>both</em> ends of the move. Reading the target alone would let a contributor rescind a
/// lead's approval by asking for <c>DRAFT</c>.
/// </remarks>
internal static class LifecycleLadder
{
    /// <summary>The two keys a ladder is gated on: the edit key, and the one that buys a sign-off or touches one.</summary>
    public sealed record Keys(string Edit, string Approve);

    public abstract record Decision
    {
        private Decision()
        {
        }

        public sealed record Move(LifecycleStatus Target) : Decision;

        /// <summary>Already there: 200 with nothing written, so a repeated click buries no change.</summary>
        public sealed record Unchanged : Decision;

        public sealed record Refused(string Message) : Decision;
    }

    public static Decision Decide(LifecycleStatus current, LifecycleStatus requested, string noun)
    {
        if (current == requested)
        {
            return new Decision.Unchanged();
        }

        return requested switch
        {
            LifecycleStatus.DRAFT or LifecycleStatus.DEPRECATED => new Decision.Move(requested),
            LifecycleStatus.IN_REVIEW => current switch
            {
                LifecycleStatus.DRAFT => new Decision.Move(LifecycleStatus.IN_REVIEW),
                LifecycleStatus.DEPRECATED => new Decision.Refused(Revived(noun)),
                _ => new Decision.Refused($"Only a draft {noun} can be submitted for review. Return this {noun} to draft first."),
            },
            LifecycleStatus.APPROVED => current switch
            {
                LifecycleStatus.IN_REVIEW => new Decision.Move(LifecycleStatus.APPROVED),
                LifecycleStatus.DEPRECATED => new Decision.Refused(Revived(noun)),
                _ => new Decision.Refused($"A {noun} is approved after it has been reviewed. Submit it for review first."),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(requested), requested, "Not a lifecycle status."),
        };
    }

    /// <summary>
    /// The key a move asks: the approve key for a sign-off and for touching one, the edit key for everything else — retiring
    /// an unsigned artifact and reviving a retired one included.
    /// </summary>
    public static string PermissionFor(LifecycleStatus current, LifecycleStatus requested, Keys keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return requested == LifecycleStatus.APPROVED || current == LifecycleStatus.APPROVED ? keys.Approve : keys.Edit;
    }

    /// <summary>Where the review record should see the status: only in review and approved are standings.</summary>
    public static ReviewStanding StandingOf(LifecycleStatus status) => status switch
    {
        LifecycleStatus.IN_REVIEW => ReviewStanding.InReview,
        LifecycleStatus.APPROVED => ReviewStanding.Approved,
        _ => ReviewStanding.OutsideReview,
    };

    private static string Revived(string noun) =>
        $"This {noun} has been deprecated. Return it to draft before taking it through review again.";
}
