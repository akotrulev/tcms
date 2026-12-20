using Tcms.Http;
using Tcms.Http.Contract;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.Bulk;

/// <summary>
/// The per-case rules of a bulk operation: given a stored case, a command and what was read about the selection, which of the three buckets the
/// case lands in. Pure — a preview and a commit both call it, so they cannot reach different verdicts for the same state.
/// </summary>
internal static class BulkVerdicts
{
    /// <summary>
    /// The sentence for a case whose stored content does not validate. The authored actions rebuild the case's whole content to write its version,
    /// so a case that cannot be rebuilt cannot be versioned and is skipped, not half-written.
    /// </summary>
    public const string NeedsASave = "Open this case and save it once — it has content that must be completed first.";

    /// <summary>The sentence for an id that names no live case of this project: deleted, a sibling project's, or fictional. Never an error, never a drop.</summary>
    public const string NoLongerHere = "This case is no longer in this project.";

    public static BulkVerdict Evaluate(TestCaseRow row, BulkCommand command, BulkContext context)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(context);
        return command switch
        {
            BulkCommand.SetStatus status => EvaluateStatus(row, status.Target, context),
            BulkCommand.SetAutomationStatus automation => EvaluateAutomation(row, automation, context),
            BulkCommand.SetOwner owner => row.OwnerId == owner.OwnerId ? new BulkVerdict.Unchanged() : new BulkVerdict.Changed(),
            BulkCommand.MoveToSuite move => EvaluateMove(row, move, context),
            BulkCommand.AddTags add => context.Tags.GetValueOrDefault(row.Id)?.IsSupersetOf(add.Tags) == true
                ? new BulkVerdict.Unchanged()
                : new BulkVerdict.Changed(),
            BulkCommand.AttachCondition attach => context.ConditionsOf(row.Id).Any(existing => existing.ConditionId == attach.ConditionId && existing.Kind == attach.Kind)
                ? new BulkVerdict.Unchanged()
                : new BulkVerdict.Changed(),
            BulkCommand.DetachCondition detach => context.ConditionsOf(row.Id).Any(existing => existing.ConditionId == detach.ConditionId)
                ? new BulkVerdict.Changed()
                : new BulkVerdict.Unchanged(),
            _ => throw new InvalidOperationException($"{command.GetType().Name} has no verdict rule."),
        };
    }

    private static BulkVerdict EvaluateAutomation(TestCaseRow row, BulkCommand.SetAutomationStatus automation, BulkContext context)
    {
        if (row.AutomationStatus == automation.Target.ToString() && row.NotAutomatableReason == automation.NotAutomatableReason)
        {
            return new BulkVerdict.Unchanged();
        }

        return context.Reconstructable(row.Id) ? new BulkVerdict.Changed() : new BulkVerdict.Skipped(NeedsASave);
    }

    private static BulkVerdict EvaluateMove(TestCaseRow row, BulkCommand.MoveToSuite move, BulkContext context)
    {
        if (row.SuiteId == move.SuiteId)
        {
            return new BulkVerdict.Unchanged();
        }

        return context.Reconstructable(row.Id) ? new BulkVerdict.Changed() : new BulkVerdict.Skipped(NeedsASave);
    }

    /// <summary>One status move: the ladder says whether the edge exists, the review policy whether it may be taken now.</summary>
    internal static BulkVerdict EvaluateStatus(TestCaseRow row, LifecycleStatus target, BulkContext context)
    {
        var current = ContractEnum.Parse<LifecycleStatus>(row.LifecycleStatus);
        var decision = LifecycleLadder.Decide(current, target, "case");
        if (decision is LifecycleLadder.Decision.Unchanged)
        {
            return new BulkVerdict.Unchanged();
        }

        if (context.ReviewRefusals.TryGetValue(row.Id, out var refusal))
        {
            return new BulkVerdict.Skipped(refusal);
        }

        return decision switch
        {
            LifecycleLadder.Decision.Refused refused => new BulkVerdict.Skipped(refused.Message),
            LifecycleLadder.Decision.Move => new BulkVerdict.Changed(),
            _ => throw new InvalidOperationException("Unmapped ladder decision."),
        };
    }
}
