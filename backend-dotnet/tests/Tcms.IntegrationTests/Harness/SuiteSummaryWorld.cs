namespace Tcms.IntegrationTests.Harness;

/// <summary>What <see cref="SuiteSummarySeeder"/> staged, named as the Java <c>SuiteRunSummaryRefreshTest</c> names it.</summary>
public sealed record SuiteSummaryWorld
{
    public required ReportingProject Acme { get; init; }

    public required ReportingProject Umbra { get; init; }

    /// <summary>Defined by the <c>smoke</c> tag rule alone: no case is filed in it.</summary>
    public required Guid TaggedSuite { get; init; }

    public required Guid FiledSuite { get; init; }

    public required Guid Run { get; init; }

    /// <summary>Tagged <c>smoke</c>, filed in the filed suite, Passed.</summary>
    public required Guid CasePassA { get; init; }

    /// <summary>Tagged <c>smoke</c>, filed nowhere, Passed.</summary>
    public required Guid CasePassB { get; init; }

    /// <summary>Tagged <c>smoke</c>, filed nowhere, Failed.</summary>
    public required Guid CaseFail { get; init; }

    /// <summary>Ran, and carries no tag when the rollup is first written.</summary>
    public required Guid CaseFourth { get; init; }

    /// <summary>In the run with no verdict, filed in the filed suite.</summary>
    public required Guid CaseUnrun { get; init; }
}
