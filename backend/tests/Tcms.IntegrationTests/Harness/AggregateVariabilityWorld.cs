namespace Tcms.IntegrationTests.Harness;

/// <summary>What <see cref="AggregateVariabilitySeeder"/> staged.</summary>
public sealed class AggregateVariabilityWorld
{
    public required ReportingProject Acme { get; init; }

    /// <summary>TC-6, which failed twice.</summary>
    public required Guid AlwaysFailing { get; init; }

    public required Guid Quarantiner { get; init; }
}
