using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using StepRow = Tcms.Repository.Persistence.TestStep;

namespace Tcms.Repository.Cases;

/// <summary>
/// Brings a case's steps in line with the submitted list (the Java <c>CaseSteps</c>). A step with an id keeps it — <c>step_result</c>
/// rows reference these ids, so a client that drops them turns every edit into a delete-and-recreate and orphans every past result —
/// and position is the payload's order. Saved before the leftovers are removed, as the Java did.
/// </summary>
internal sealed class CaseSteps(TcmsDbContext db, ICompanyContext companyContext, IIdGenerator ids)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<IReadOnlyList<StepRow>> ReconcileAsync(
        Guid caseId, IReadOnlyList<CaseEdit.StepEdit> submitted, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(submitted);
        var existing = (await db.Set<StepRow>()
                .Where(step => step.CaseId == caseId)
                .OrderBy(step => step.Position).ThenBy(step => step.Id)
                .ToListAsync(cancellationToken))
            .ToDictionary(step => step.Id);

        var result = new List<StepRow>(submitted.Count);
        for (var position = 0; position < submitted.Count; position++)
        {
            var edit = submitted[position];
            if (edit.Id is { } id && existing.Remove(id, out var step))
            {
                step.ApplyEdit(position, edit);
            }
            else
            {
                step = StepRow.Of(ids.NewId(), CompanyId, caseId, position, edit);
                db.Add(step);
            }

            result.Add(step);
        }

        db.RemoveRange(existing.Values);
        return result;
    }
}
