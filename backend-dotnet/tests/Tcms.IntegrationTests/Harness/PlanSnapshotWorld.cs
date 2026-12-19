namespace Tcms.IntegrationTests.Harness;

/// <summary>What <see cref="PlanSnapshotSeeder"/> staged, named as the Java <c>PlanSnapshotRefreshTest</c> names it.</summary>
public sealed record PlanSnapshotWorld
{
    public required ReportingProject Acme { get; init; }

    public required ReportingProject Umbra { get; init; }

    public required Guid Plan { get; init; }

    public required Guid DefaultConfiguration { get; init; }

    public required Guid SecondConfiguration { get; init; }

    /// <summary>Failed then Passed on the default configuration, and Failed on the second.</summary>
    public required Guid CaseTwice { get; init; }

    /// <summary>In scope, ran once.</summary>
    public required Guid CaseOnce { get; init; }

    /// <summary>In scope and never executed.</summary>
    public required Guid CaseNeverRun { get; init; }

    /// <summary>Executed inside the plan's run and not in its scope.</summary>
    public required Guid CaseOutOfScope { get; init; }
}
