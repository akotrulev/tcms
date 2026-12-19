using Microsoft.EntityFrameworkCore;
using Tcms.Repository.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Cases;

/// <summary>
/// A case's organisational tags on the write side (the Java <c>CaseTags</c>). A set: <c>case_tag</c>'s key is <c>(case_id, tag)</c>.
/// Null is "leave them alone", an empty list clears — the one instruction a reconcile must tell apart, since a bulk action that
/// reconstructed a request without mentioning tags would otherwise strip the case out of every tag-resolved suite.
/// </summary>
internal sealed class CaseTags(TcmsDbContext db, ICompanyContext companyContext)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task ReconcileAsync(Guid caseId, IReadOnlyList<string>? submitted, CancellationToken cancellationToken)
    {
        if (submitted is null)
        {
            return;
        }

        var wanted = submitted.ToHashSet(StringComparer.Ordinal);
        var carried = await db.Set<CaseTag>().Where(row => row.CaseId == caseId).ToListAsync(cancellationToken);
        var stale = carried.Where(row => !wanted.Contains(row.Tag)).ToList();
        var alreadyCarried = carried.Where(row => wanted.Contains(row.Tag)).Select(row => row.Tag).ToHashSet(StringComparer.Ordinal);

        if (stale.Count > 0)
        {
            db.RemoveRange(stale);
            await db.SaveChangesAsync(cancellationToken);
        }

        db.AddRange(submitted.Where(tag => !alreadyCarried.Contains(tag)).Select(tag => CaseTag.Of(CompanyId, caseId, tag)));
    }
}
