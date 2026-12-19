using Tcms.Reporting.Analytics;

namespace Tcms.Reporting.UnitTests.Analytics;

/// <summary>
/// An <see cref="IDeliveryFacts"/> that answers from lists handed to it — the Java <c>AnalyticsFacts</c>. The three analytics
/// are arithmetic over rows; the SQL itself is <c>AnalyticsIsolationTests</c>'.
/// </summary>
internal sealed class AnalyticsFacts : IDeliveryFacts
{
    public ReleaseBaseline? Release { get; init; }

    public IReadOnlyList<ReleaseIssue> Scope { get; init; } = [];

    public IReadOnlyList<CompletedIssue> Completed { get; init; } = [];

    public IReadOnlyList<FlowIssue> Population { get; init; } = [];

    /// <summary>The bound the last completion or population read was asked with.</summary>
    public DateTimeOffset? AskedBound { get; private set; }

    public Task<ReleaseBaseline?> ReleaseAsync(Guid projectId, Guid releaseId, CancellationToken cancellationToken) =>
        Task.FromResult(Release);

    public Task<IReadOnlyList<ReleaseIssue>> ReleaseScopeAsync(Guid projectId, Guid releaseId, CancellationToken cancellationToken) =>
        Task.FromResult(Scope);

    public Task<IReadOnlyList<CompletedIssue>> CompletedSinceAsync(
        Guid projectId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        AskedBound = since;
        return Task.FromResult(Completed);
    }

    public Task<IReadOnlyList<FlowIssue>> FlowPopulationAsync(
        Guid projectId, DateTimeOffset createdBefore, CancellationToken cancellationToken)
    {
        AskedBound = createdBefore;
        return Task.FromResult(Population);
    }
}
