namespace Tcms.IntegrationTests.Harness;

/// <summary>What <see cref="FactRefreshSeeder"/> staged, named as the Java <c>ExecutionFactRefreshTest</c> names it.</summary>
public sealed record FactRefreshWorld
{
    public required ReportingProject Acme { get; init; }

    public required ReportingProject Umbra { get; init; }

    public required Guid Suite { get; init; }

    public required Guid OtherSuite { get; init; }

    public required Guid Run { get; init; }

    /// <summary>Recorded Passed, fully classified.</summary>
    public required Guid Rich { get; init; }

    /// <summary>An execution with no result.</summary>
    public required Guid Planned { get; init; }

    /// <summary>Recorded, then reclassified and moved between refreshes.</summary>
    public required Guid Moved { get; init; }

    /// <summary>Recorded, then amended between refreshes.</summary>
    public required Guid Amended { get; init; }

    /// <summary>Recorded, then soft-deleted.</summary>
    public required Guid Removed { get; init; }

    /// <summary>Recorded, filed in no suite.</summary>
    public required Guid Unfiled { get; init; }

    /// <summary>Umbra's only case.</summary>
    public required Guid Foreign { get; init; }

    public required Guid Billing { get; init; }

    public required Guid Search { get; init; }

    public required Guid Later { get; init; }
}
