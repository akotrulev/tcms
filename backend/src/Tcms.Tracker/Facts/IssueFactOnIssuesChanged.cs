using Tcms.Tenancy;

namespace Tcms.Tracker.Facts;

/// <summary>The Java <c>IssueFactOnIssuesChanged</c>: feeds <c>issue_fact</c> from <c>tracker.issues_changed</c>.</summary>
internal sealed class IssueFactOnIssuesChanged(IIssueFactProjection projection) : IOutboxHandler<StateChanged>
{
    public Task HandleAsync(OutboxMessage message, StateChanged payload, CancellationToken cancellationToken) =>
        projection.RefreshAsync(cancellationToken);
}
