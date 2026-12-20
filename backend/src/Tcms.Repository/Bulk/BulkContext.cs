using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;
using SuiteEntity = Tcms.Repository.Persistence.Suite;

namespace Tcms.Repository.Bulk;

/// <summary>
/// Everything one bulk run reads about its selection, once, so the per-row rules are lookups and not queries (the Java private <c>Context</c>).
/// Only what the command needs is loaded: an authored command (a move, an automation change) needs the live suites, the vocabulary, each case's
/// attachments, declines and classifications to rebuild its <see cref="CaseEdit"/>; the others need one collection or none.
/// </summary>
/// <param name="RetainedAtTarget">The suite-attachment ids still reaching the destination of a move: the declines worth keeping.</param>
/// <param name="PriorEdits">Each selected case's current content as an edit, present only when the stored row validates (a case in this map is "reconstructable").</param>
/// <param name="ReviewRefusals">The review policy's sentence for each case an approval would be refused on, keyed by id.</param>
internal sealed record BulkContext(
    IReadOnlyList<SuiteEntity> LiveSuites,
    IReadOnlySet<Guid> LiveSuiteIds,
    IReadOnlyList<ClassificationDimension> Vocabularies,
    Dictionary<Guid, HashSet<string>> Tags,
    Dictionary<Guid, List<CaseCondition>> Conditions,
    Dictionary<Guid, List<Guid>> Declines,
    IReadOnlySet<Guid> RetainedAtTarget,
    IReadOnlyDictionary<Guid, IReadOnlySet<Guid>> Classifications,
    IReadOnlyDictionary<Guid, CaseEdit> PriorEdits,
    IReadOnlyDictionary<Guid, string> ReviewRefusals)
{
    public IReadOnlyList<CaseCondition> ConditionsOf(Guid caseId) =>
        Conditions.TryGetValue(caseId, out var rows) ? rows : [];

    public IReadOnlySet<Guid> ClassificationOf(Guid caseId) =>
        Classifications.TryGetValue(caseId, out var values) ? values : new HashSet<Guid>();

    /// <summary>The ids of the attachments of one kind, in stored order.</summary>
    public IReadOnlyList<Guid> ConditionIdsOf(Guid caseId, string kind) =>
        [.. ConditionsOf(caseId).Where(row => row.Kind == kind && row.ConditionId is not null).Select(row => row.ConditionId!.Value)];

    public IReadOnlyList<Guid> DeclinedIdsOf(Guid caseId) =>
        Declines.TryGetValue(caseId, out var ids) ? ids : [];

    /// <summary>The declines a move to the target keeps: the ones whose rule still reaches it.</summary>
    public IReadOnlyList<Guid> RetainedDeclinesOf(Guid caseId) =>
        [.. DeclinedIdsOf(caseId).Where(RetainedAtTarget.Contains)];

    /// <summary>Whether the stored case validates as an edit: one that does not cannot be versioned, so an authored change to it is skipped.</summary>
    public bool Reconstructable(Guid caseId) => PriorEdits.ContainsKey(caseId);
}
