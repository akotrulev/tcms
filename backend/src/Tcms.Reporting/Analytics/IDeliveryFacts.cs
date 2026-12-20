namespace Tcms.Reporting.Analytics;

/// <summary>The rows the three delivery analytics are computed from. The unit tests answer it from lists.</summary>
internal interface IDeliveryFacts
{
    /// <summary>One release's identity and baseline, or null when the id names nothing in this project.</summary>
    Task<ReleaseBaseline?> ReleaseAsync(Guid projectId, Guid releaseId, CancellationToken cancellationToken);

    /// <summary>Every counted issue of one release, targeting or in it.</summary>
    Task<IReadOnlyList<ReleaseIssue>> ReleaseScopeAsync(Guid projectId, Guid releaseId, CancellationToken cancellationToken);

    /// <summary>The issues completed at or after <paramref name="since"/>, ordered by type name.</summary>
    Task<IReadOnlyList<CompletedIssue>> CompletedSinceAsync(
        Guid projectId, DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Every non-deleted issue created before <paramref name="createdBefore"/>.</summary>
    Task<IReadOnlyList<FlowIssue>> FlowPopulationAsync(
        Guid projectId, DateTimeOffset createdBefore, CancellationToken cancellationToken);
}
