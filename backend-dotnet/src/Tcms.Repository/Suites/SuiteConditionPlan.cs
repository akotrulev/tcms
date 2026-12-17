using Tcms.Repository.Persistence;

namespace Tcms.Repository.Suites;

/// <summary>
/// What bringing a suite's attachments in line with two submitted lists changes — the algorithm of the Java
/// <c>SuiteConditions.reconcile</c>, as a pure function of the stored rows.
/// </summary>
/// <remarks>
/// Rows are rewritten <em>in place</em> where they can be: <c>case_condition_optout</c> keys on the attachment's id and cascades
/// with it, so a clear-and-reinsert would discard every case's opt-out on every save of the suite.
/// </remarks>
internal sealed record SuiteConditionPlan(
    IReadOnlyList<SuiteCondition> Stale,
    IReadOnlyList<(SuiteCondition Row, int Position)> Moved,
    IReadOnlyList<(Guid ConditionId, string Kind, int Position)> Added)
{
    /// <param name="rows">The suite's attachments in position order, inline rows excluded.</param>
    /// <param name="live">The library entries among them the project still offers.</param>
    public static SuiteConditionPlan Compute(
        IReadOnlyList<SuiteCondition> rows,
        IReadOnlySet<Guid> live,
        IReadOnlyList<Guid> preconditions,
        IReadOnlyList<Guid> postconditions)
    {
        var stale = new List<SuiteCondition>();
        var moved = new List<(SuiteCondition, int)>();
        var added = new List<(Guid, string, int)>();

        foreach (var (kind, wanted) in new[] { (SuiteCondition.Pre, preconditions), (SuiteCondition.Post, postconditions) })
        {
            var reusable = new Dictionary<Guid, SuiteCondition>();
            var order = new List<Guid>();
            foreach (var row in rows.Where(row => row.Kind == kind))
            {
                // A retired entry is not a candidate for removal (the first save of a suite attaching one would silently drop it)
                // and not reusable either: validation would have refused it, so it cannot be in the wanted list.
                var conditionId = row.ConditionId!.Value;
                if (!live.Contains(conditionId))
                {
                    continue;
                }

                if (reusable.TryAdd(conditionId, row))
                {
                    order.Add(conditionId);
                }
                else
                {
                    stale.Add(row);
                }
            }

            var position = 0;
            foreach (var conditionId in wanted)
            {
                if (reusable.Remove(conditionId, out var existing))
                {
                    moved.Add((existing, position));
                }
                else
                {
                    added.Add((conditionId, kind, position));
                }

                position++;
            }

            // Attached, still offered, not resubmitted: withdrawn, and every case's opt-out against it with it.
            stale.AddRange(order.Where(reusable.ContainsKey).Select(conditionId => reusable[conditionId]));
        }

        return new SuiteConditionPlan(stale, moved, added);
    }
}
