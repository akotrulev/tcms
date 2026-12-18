namespace Tcms.Execution;

/// <summary>
/// The one seam through which <c>execution</c> reads <c>repository</c>'s tables — the Java <c>CaseFacts</c> (plan 028 D8).
/// Declared in plan 028 Q4 with the one read its agreement test compares with <c>repository</c>'s own union; plan 028 B2
/// implements it and adds the other reads.
/// </summary>
public interface ICaseFacts
{
    /// <summary>
    /// Every case in the suite by the whole union (filed, added, tagged), deduplicated, <em>soft-deleted ones included</em>:
    /// a suite's history says what a run covered at the time.
    /// </summary>
    Task<IReadOnlyList<Guid>> CaseIdsInSuiteAsync(Guid projectId, Guid suiteId, CancellationToken cancellationToken);
}
