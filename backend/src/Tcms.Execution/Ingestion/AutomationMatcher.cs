using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Execution.Ingestion;

/// <summary>
/// Which case each parsed result is about — the Java <c>AutomationMatcher</c>: the case's own <c>automation_key</c>, then a
/// display key inside the name, then a mapping a person confirmed, else nothing. One lookup per rung over the whole report,
/// never one per test.
/// </summary>
internal sealed class AutomationMatcher(TcmsDbContext db, ICaseFacts cases)
{
    /// <returns>A list parallel to <paramref name="results"/>. Several results naming one case are all returned.</returns>
    public async Task<IReadOnlyList<CaseMatch>> MatchAsync(
        Guid projectId, IReadOnlyList<IngestedResult> results, CancellationToken cancellationToken)
    {
        var matches = MatchLadder.Unmatched(results);

        var byAutomationKey = await cases.CaseIdsByAutomationKeyAsync(
            projectId, MatchLadder.NamesStillOpen(matches, result => result.FullName), cancellationToken);
        matches = MatchLadder.Resolve(
            matches,
            MatchKinds.AutomationKey,
            result => byAutomationKey.TryGetValue(result.FullName, out var caseId) ? caseId : null);

        var byDisplayKey = await cases.CaseIdsByDisplayKeyAsync(
            projectId,
            [.. MatchLadder.NamesStillOpen(matches, result => result.FullName).SelectMany(MatchLadder.DisplayKeysIn).Distinct(StringComparer.Ordinal)],
            cancellationToken);
        matches = MatchLadder.Resolve(
            matches, MatchKinds.DisplayKey, result => MatchLadder.SoleCase(result.FullName, byDisplayKey));

        // Company-wide on purpose: the mapping's unique key is the company's.
        var names = MatchLadder.NamesStillOpen(matches, result => result.NormalizedName);
        var byMapping = names.Count == 0
            ? []
            : await db.Set<AutomationKeyMapping>().AsNoTracking()
                .Where(mapping => names.Contains(mapping.NormalizedTestName))
                .ToDictionaryAsync(mapping => mapping.NormalizedTestName, mapping => mapping.CaseId, StringComparer.Ordinal, cancellationToken);
        return MatchLadder.Resolve(
            matches,
            MatchKinds.LearnedMapping,
            result => byMapping.TryGetValue(result.NormalizedName, out var caseId) ? caseId : null);
    }
}
