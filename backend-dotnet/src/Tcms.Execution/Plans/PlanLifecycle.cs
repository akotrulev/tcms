using Tcms.Execution.Persistence;
using Tcms.Project;

namespace Tcms.Execution.Plans;

/// <summary>
/// The plan ladder — the Java <c>PlanLifecycle</c>: which moves exist between DRAFT, IN_REVIEW and APPROVED, and which key each
/// edge costs. The gate is decided by the edge, not by the target: taking an approval back is an approval act too.
/// </summary>
internal static class PlanLifecycle
{
    public const string EditPlan = "plan:edit";
    public const string ApprovePlan = "plan:approve";

    internal abstract record Decision
    {
        private Decision()
        {
        }

        internal sealed record Move(string Target) : Decision;

        /// <summary>Already there: 200 and nothing written, so a repeated click buries nothing.</summary>
        internal sealed record Unchanged : Decision;

        /// <summary>A move the ladder does not have, with the sentence naming the way forward.</summary>
        internal sealed record Refused(string Message) : Decision;
    }

    /// <summary>The status a request names, or null for anything that is not one.</summary>
    public static string? Parse(string? value) => value?.Trim().ToUpperInvariant() switch
    {
        PlanStatus.Draft => PlanStatus.Draft,
        PlanStatus.InReview => PlanStatus.InReview,
        PlanStatus.Approved => PlanStatus.Approved,
        _ => null,
    };

    /// <summary>Total over all nine pairs: the gate runs before the move is judged, so a refused pair still has a price.</summary>
    public static string PermissionFor(string current, string requested) =>
        requested == PlanStatus.Approved || current == PlanStatus.Approved ? ApprovePlan : EditPlan;

    public static Decision Decide(string current, string requested)
    {
        if (current == requested)
        {
            return new Decision.Unchanged();
        }

        return requested switch
        {
            PlanStatus.InReview when current != PlanStatus.Draft =>
                new Decision.Refused("Only a draft plan can be submitted for review. Return this plan to draft first."),
            PlanStatus.Approved when current != PlanStatus.InReview =>
                new Decision.Refused("A plan is approved after it has been reviewed. Submit it for review first."),
            _ => new Decision.Move(requested),
        };
    }

    /// <summary>Where a status sits relative to review, which is all the review record knows of this ladder.</summary>
    public static ReviewStanding StandingOf(string status) => status switch
    {
        PlanStatus.InReview => ReviewStanding.InReview,
        PlanStatus.Approved => ReviewStanding.Approved,
        _ => ReviewStanding.OutsideReview,
    };

    /// <summary>The audit verb of a move, by where the plan landed.</summary>
    public static string ActionFor(string target) => target switch
    {
        PlanStatus.InReview => "plan.submitted",
        PlanStatus.Approved => "plan.approved",
        _ => "plan.withdrawn",
    };
}
