namespace Tcms.IntegrationTests.Harness;

/// <summary>What <see cref="AggregateCrossCheckSeeder"/> staged.</summary>
public sealed class AggregateCrossCheckWorld
{
    public required ReportingProject Acme { get; init; }

    /// <summary>A Test Lead of the project, who reads the plan's statistics.</summary>
    public required Guid Lead { get; init; }

    public required Guid Plan { get; init; }

    public required Guid RunOne { get; init; }

    public required Guid Checkout { get; init; }
}
