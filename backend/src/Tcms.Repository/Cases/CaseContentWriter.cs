namespace Tcms.Repository.Cases;

/// <summary>
/// The four reconciles a case save runs, in the order the Java ran them, so a create and an update cannot disagree about what a save
/// writes: steps, classification, the case's own attachments and its opt-outs, then tags. All of them stage rows; the caller saves.
/// </summary>
/// <remarks>
/// They run BEFORE the render, because the response IS the version snapshot: rendering first would report the classification, conditions
/// and tags the case had on the way in, and the row, the response and the recorded history would each say something different.
/// </remarks>
internal sealed class CaseContentWriter(CaseSteps steps, CaseClassifications classifications, CaseConditions conditions, CaseTags tags)
{
    public async Task ReconcileAsync(
        Guid caseId,
        CaseEdit edit,
        IReadOnlyList<string>? submittedTags,
        ClassificationVocabulary vocabulary,
        CaseConditions.Reaching reaching,
        IReadOnlySet<Guid> retained,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(edit);
        ArgumentNullException.ThrowIfNull(reaching);
        await steps.ReconcileAsync(caseId, edit.Steps, cancellationToken);
        await classifications.ReconcileAsync(caseId, edit.ClassificationValueIds, vocabulary, cancellationToken);
        await conditions.ReconcileAsync(caseId, edit.PreconditionIds, edit.PostconditionIds, cancellationToken);
        await conditions.ReconcileOptoutsAsync(caseId, reaching.Declinable, retained, edit.DeclinedConditionIds, cancellationToken);
        await tags.ReconcileAsync(caseId, submittedTags, cancellationToken);
    }
}
