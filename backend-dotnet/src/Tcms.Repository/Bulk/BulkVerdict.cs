namespace Tcms.Repository.Bulk;

/// <summary>
/// What a bulk operation decided about <em>one</em> case (the Java sealed <c>BulkVerdict</c>). Three buckets, and every requested id lands in
/// exactly one: <c>changed + unchanged + skipped == total</c> is the invariant the response rests on, on the one screen whose purpose is telling the
/// user exactly what happened to their selection. A fourth outcome, or a silent drop, makes the dialog's numbers not add up.
/// </summary>
internal abstract record BulkVerdict
{
    private BulkVerdict()
    {
    }

    /// <summary>The variant's name, which is what <c>tcms.repository.bulk.items</c> tags as its <c>verdict</c>.</summary>
    public string Name => GetType().Name;

    /// <summary>The case will change (preview) or did change (commit).</summary>
    public sealed record Changed : BulkVerdict;

    /// <summary>Already in the requested state: compliant, not failed, so it carries no warning on an operation that did exactly what was asked.</summary>
    public sealed record Unchanged : BulkVerdict;

    /// <summary>
    /// The case could not be changed, with a sentence the UI shows beside its key. Specific ("A draft must be reviewed before it can be approved"
    /// and not "invalid transition"): it is the only thing telling the user what to do differently.
    /// </summary>
    public sealed record Skipped(string Reason) : BulkVerdict;
}
