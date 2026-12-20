using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Repository.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Cases;

/// <summary>
/// A case's classification assignments — the Java <c>CaseClassifications</c>: the read half (B3) and the reconcile a case write runs (B4).
/// </summary>
internal sealed class CaseClassifications(TcmsDbContext db, ICompanyContext companyContext)
{
    /// <summary>
    /// Brings the stored assignments in line with <paramref name="submitted"/>, restricted to values the project still offers: an assignment
    /// to a retired value is not shown, so it is not this save's to remove. The removals are flushed before the inserts, because
    /// <c>case_classification_integrity</c> refuses a second value on a single-cardinality axis and a replacement would meet it mid-save.
    /// </summary>
    public async Task ReconcileAsync(
        Guid caseId, IReadOnlyList<Guid> submitted, ClassificationVocabulary vocabulary, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(submitted);
        ArgumentNullException.ThrowIfNull(vocabulary);
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var wanted = submitted.ToHashSet();
        var offered = vocabulary.LiveValueIds;
        var carried = (await db.Set<CaseClassification>().Where(row => row.CaseId == caseId).ToListAsync(cancellationToken))
            .Where(row => offered.Contains(row.ValueId))
            .ToList();
        var stale = carried.Where(row => !wanted.Contains(row.ValueId)).ToList();
        var alreadyCarried = carried.Where(row => wanted.Contains(row.ValueId)).Select(row => row.ValueId).ToHashSet();

        if (stale.Count > 0)
        {
            db.RemoveRange(stale);
            await db.SaveChangesAsync(cancellationToken);
        }

        db.AddRange(submitted.Where(valueId => !alreadyCarried.Contains(valueId)).Select(valueId =>
            CaseClassification.Of(companyId, caseId, valueId, vocabulary.DimensionOf(valueId)
                ?? throw new InvalidOperationException("A validated classification value has a dimension."))));
    }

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
