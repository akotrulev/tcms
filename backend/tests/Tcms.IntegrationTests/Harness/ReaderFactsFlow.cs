namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The delivery step before a reader is asked (plan 036 Q1): burn-up and readiness read <c>issue_fact</c> and <c>execution_fact</c>,
/// which the shared host's frozen clock never fills by itself, so a test fills both for its company first (plan 029 D17).
/// </summary>
public sealed class ReaderFactsFlow(TcmsAppFactory host)
{
    /// <summary>Projects the company's issues into <c>issue_fact</c>, then its recorded executions into <c>execution_fact</c>.</summary>
    public async Task DeliverAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await new TrackerProjections(host).RefreshIssueFactsAsync(companyId, cancellationToken);
        await new ReportingRefreshFlow(host).FactsAsync(companyId, cancellationToken);
    }
}
