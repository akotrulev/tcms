using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Repository.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Suites;

/// <summary>
/// One suite's two condition lists on the write side (the Java <c>SuiteConditions</c>). Its rule is
/// <see cref="SuiteConditionPlan"/>; this reads the rows, stages the plan, and leaves the save to the caller's transaction.
/// </summary>
internal sealed class SuiteConditions(TcmsDbContext db, ConditionLibrary library, IIdGenerator ids)
{
    /// <summary>
    /// The suite's attachments of one kind, in order, restricted to entries the project still offers: the stored half of
    /// "acceptable", and the value an edit carries when the request omits the field — the same implementation, or a condition
    /// disappears on a save that never mentioned it.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> LiveAttachedIdsOfAsync(Guid suiteId, string kind, CancellationToken cancellationToken)
    {
        var rows = await AttachmentsAsync(suiteId, cancellationToken);
        var live = await LiveAmongAsync(rows, cancellationToken);
        return [.. rows.Where(row => row.Kind == kind && live.Contains(row.ConditionId!.Value)).Select(row => row.ConditionId!.Value)];
    }

    /// <param name="companyId">Written onto every new row: RLS refuses an insert whose value is not the open company.</param>
    public async Task ReconcileAsync(
        Guid suiteId,
        IReadOnlyList<Guid> preconditions,
        IReadOnlyList<Guid> postconditions,
        Guid companyId,
        CancellationToken cancellationToken)
    {
        var rows = await AttachmentsAsync(suiteId, cancellationToken);
        var live = await LiveAmongAsync(rows, cancellationToken);
        var plan = SuiteConditionPlan.Compute(rows, live, preconditions, postconditions);
        foreach (var (row, position) in plan.Moved)
        {
            row.MoveTo(position);
        }

        db.RemoveRange(plan.Stale);
        db.AddRange(plan.Added.Select(added =>
            SuiteCondition.Of(ids.NewId(), companyId, suiteId, added.ConditionId, added.Kind, added.Position)));
    }

    /// <summary>Tracked: the plan moves and removes these very rows.</summary>
    private async Task<IReadOnlyList<SuiteCondition>> AttachmentsAsync(Guid suiteId, CancellationToken cancellationToken) =>
        await SuiteConditionQueries.LibraryAttachments(db, [suiteId]).ToListAsync(cancellationToken);

    private async Task<IReadOnlySet<Guid>> LiveAmongAsync(IReadOnlyList<SuiteCondition> rows, CancellationToken cancellationToken) =>
        (await library.LiveByIdsAsync([.. rows.Select(row => row.ConditionId!.Value).Distinct()], cancellationToken)).Keys.ToHashSet();
}
