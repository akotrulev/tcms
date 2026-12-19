namespace Tcms.Tracker;

/// <summary>The Java <c>IssueFactProjection</c>: the only writer of <c>issue_fact</c>.</summary>
public interface IIssueFactProjection
{
    /// <summary>Re-projects every issue of the scope's company; answers how many rows were written.</summary>
    Task<int> RefreshAsync(CancellationToken cancellationToken);
}
