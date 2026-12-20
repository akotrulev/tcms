namespace Tcms.Tracker;

/// <summary>The Java <c>DocLinkProjection</c>: the mirror of the links from issues into documentation.</summary>
public interface IDocLinkProjection
{
    /// <summary>Rebuilds <c>issue_doc_link</c> for the scope's company; answers how many links were mirrored.</summary>
    Task<int> RefreshAsync(CancellationToken cancellationToken);
}
