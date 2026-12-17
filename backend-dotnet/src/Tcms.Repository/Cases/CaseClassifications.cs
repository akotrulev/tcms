using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Repository.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Cases;

/// <summary>
/// A case's classification assignments — the Java <c>CaseClassifications</c>. B3 owns the read half; the reconcile a case write
/// runs lands with B4, which owns its inputs.
/// </summary>
internal sealed class CaseClassifications(TcmsDbContext db)
{
    /// <summary>
    /// The values a case carries that the vocabulary still offers, ordered. An assignment to a retired value stays stored so
    /// history reads true, and never shows: no live value to name.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> LiveValueIdsOfAsync(
        Guid caseId, IReadOnlyList<ClassificationDimension> vocabularies, CancellationToken cancellationToken)
    {
        var offered = vocabularies.SelectMany(dimension => dimension.Values).Select(value => value.Id).ToHashSet();
        var carried = await db.Set<CaseClassification>().AsNoTracking()
            .Where(row => row.CaseId == caseId)
            .Select(row => row.ValueId)
            .ToListAsync(cancellationToken);
        return [.. carried.Where(offered.Contains).Distinct().Order()];
    }
}
