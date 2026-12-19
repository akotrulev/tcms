namespace Tcms.IntegrationTests.Harness;

/// <summary>What <see cref="RunSummarySeeder"/> staged.</summary>
public sealed class RunSummaryWorld
{
    public required ReportingProject Acme { get; init; }

    public required ReportingProject Umbra { get; init; }

    public required Guid Alice { get; init; }

    public required Guid Run { get; init; }

    /// <summary>A run that exists and has been executed by nobody.</summary>
    public required Guid EmptyRun { get; init; }

    public required Guid UmbraRun { get; init; }

    public required Guid Checkout { get; init; }

    public required Guid PassedOne { get; init; }

    public required Guid PassedTwo { get; init; }

    public required Guid Failed { get; init; }

    public required Guid Blocked { get; init; }

    /// <summary>TC-5: in the run, with no result recorded.</summary>
    public required Guid Unrecorded { get; init; }
}
