namespace Tcms.IntegrationTests.Harness;

/// <summary>What <see cref="AggregateSelectionSeeder"/> staged: the ids a selection facet names.</summary>
public sealed class AggregateSelectionWorld
{
    public required ReportingProject Acme { get; init; }

    public required Guid PlanA { get; init; }

    public required Guid PlanB { get; init; }

    public required Guid Firefox { get; init; }

    public required Guid Payments { get; init; }

    public required Guid Refunds { get; init; }
}
