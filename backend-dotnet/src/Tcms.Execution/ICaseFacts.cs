using Tcms.Http.Contract;

namespace Tcms.Execution;

/// <summary>
/// The one seam through which <c>execution</c> reads <c>repository</c>'s tables — the Java <c>CaseFacts</c> (plan 028 D8):
/// cases, pinned versions, suites, tags and flakes, as SQL. Nothing else in this module names those tables, and nothing
/// here references <c>Tcms.Repository</c>. Every read runs in the caller's company (row-level security); the project is a
/// predicate, because a sibling project's id passes both RLS and the foreign keys.
/// </summary>
public interface ICaseFacts
{
    /// <summary>
    /// Each case version as it read when it was authored, by version id. A version that names nothing is absent.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, PinnedCase>> PinnedCasesAsync(IReadOnlyCollection<Guid> caseVersionIds, CancellationToken cancellationToken);

    /// <summary>How many live cases each plan's scope covers. A plan covering none is absent, not zero.</summary>
    Task<IReadOnlyDictionary<Guid, long>> CaseCountsByPlanAsync(
        Guid projectId, IReadOnlyCollection<Guid> planIds, CancellationToken cancellationToken);

    /// <summary>The live cases a plan's scope covers, in key order — the same expansion <see cref="CaseCountsByPlanAsync"/> counts.</summary>
    Task<IReadOnlyList<Guid>> CaseIdsInPlanScopeAsync(Guid projectId, Guid planId, CancellationToken cancellationToken);

    /// <summary>
    /// The live cases a run's three-armed scope covers, in key order: named cases, the members of named suites (filed, added or
    /// tagged) and every case carrying a named tag. No arm, no case.
    /// </summary>
    Task<IReadOnlyList<Guid>> CaseIdsInRunScopeAsync(
        Guid projectId,
        IReadOnlyCollection<Guid> caseIds,
        IReadOnlyCollection<Guid> suiteIds,
        IReadOnlyCollection<string> tags,
        CancellationToken cancellationToken);

    /// <summary>The live cases a plan's scope covers, in key order, each with the suite it is filed in now (if any).</summary>
    Task<IReadOnlyList<ScopedCase>> CasesInPlanScopeAsync(Guid projectId, Guid planId, CancellationToken cancellationToken);

    /// <summary><see cref="CaseIdsInPlanScopeAsync"/> over several plans at once. A plan covering none is absent.</summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlySet<Guid>>> CaseIdsByPlansAsync(
        Guid projectId, IReadOnlyCollection<Guid> planIds, CancellationToken cancellationToken);

    /// <summary>
    /// The project's live, unarchived plans whose scope holds a case that is not <c>APPROVED</c> — what the run gate would refuse —
    /// in the plan list's key order.
    /// </summary>
    Task<IReadOnlyList<PlansBlockedFromRunning>> PlansBlockedByUnapprovedCasesAsync(Guid projectId, CancellationToken cancellationToken);

    /// <summary>
    /// The live cases each of a plan's sections covers, by section name. The parts may exceed the plan's total; an empty
    /// section is absent.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, long>>> CaseCountsBySectionAsync(
        Guid projectId, IReadOnlyCollection<Guid> planIds, CancellationToken cancellationToken);

    /// <summary>Of <paramref name="ids"/>, those naming a live suite of this project.</summary>
    Task<IReadOnlySet<Guid>> LiveSuiteIdsAsync(Guid projectId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Of <paramref name="ids"/>, those naming a live case of this project.</summary>
    Task<IReadOnlySet<Guid>> LiveCaseIdsAsync(Guid projectId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>The display keys of the live cases among <paramref name="caseIds"/> that are not <c>APPROVED</c>, in key order.</summary>
    Task<IReadOnlyList<string>> UnapprovedCasesAsync(Guid projectId, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken);

    /// <summary>The live case of this project carrying each <c>automation_key</c>, matched exactly as sent. A key matching none is absent.</summary>
    Task<IReadOnlyDictionary<string, Guid>> CaseIdsByAutomationKeyAsync(
        Guid projectId, IReadOnlyCollection<string> keys, CancellationToken cancellationToken);

    /// <summary>The live case of this project under each display key. A key matching none is absent.</summary>
    Task<IReadOnlyDictionary<string, Guid>> CaseIdsByDisplayKeyAsync(
        Guid projectId, IReadOnlyCollection<string> keys, CancellationToken cancellationToken);

    /// <summary>The display keys of these cases, <em>deleted ones included</em>: a stale binding must still be readable.</summary>
    Task<IReadOnlyDictionary<Guid, string>> CaseKeysAsync(
        Guid projectId, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken);

    /// <summary>Which of these cases somebody has quarantined.</summary>
    Task<IReadOnlySet<Guid>> QuarantinedCaseIdsAsync(IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken);

    /// <summary>Each live case's current version row, the write half of the pin. A case with no version row is absent.</summary>
    Task<IReadOnlyDictionary<Guid, Guid>> CurrentVersionIdsAsync(
        Guid projectId, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken);

    /// <summary>The version one live case of this project is on, or null when the case is not reachable.</summary>
    Task<int?> CurrentVersionNoAsync(Guid projectId, Guid caseId, CancellationToken cancellationToken);

    /// <summary>Every authored version of one case, oldest first.</summary>
    Task<IReadOnlyList<VersionMark>> VersionMarkersAsync(Guid caseId, CancellationToken cancellationToken);

    /// <summary>
    /// Every case in the suite by the whole union (filed, added, tagged), deduplicated, <em>soft-deleted ones included</em>:
    /// a suite's history says what a run covered at the time.
    /// </summary>
    Task<IReadOnlyList<Guid>> CaseIdsInSuiteAsync(Guid projectId, Guid suiteId, CancellationToken cancellationToken);

    /// <summary>Every composition version of one suite, oldest first.</summary>
    Task<IReadOnlyList<VersionMark>> SuiteVersionMarkersAsync(Guid suiteId, CancellationToken cancellationToken);
}
