namespace Tcms.Repository.Health;

/// <summary>
/// The Java <c>SpecLinkage</c>: <c>unlinked</c> and <c>outdated_spec_changed</c>, derived from the <c>case_doc_link</c> mirror the same
/// recompute rewrote earlier in its unit of work.
/// </summary>
public interface ISpecLinkage
{
    Task<int> RecomputeLinkageSignalsAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
