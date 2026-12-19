namespace Tcms.IntegrationTests.Harness;

/// <summary>What <see cref="CoverageMatrixSeeder"/> staged.</summary>
public sealed class CoverageMatrixWorld
{
    public required ReportingProject Acme { get; init; }

    public required ReportingProject Umbra { get; init; }

    /// <summary>DOC-1, "Payments": the specification with its links.</summary>
    public required Guid Spec { get; init; }

    /// <summary>DOC-2: one statement and no link.</summary>
    public required Guid UnlinkedPage { get; init; }

    /// <summary>DOC-3: prose only, no statement at all.</summary>
    public required Guid ProsePage { get; init; }

    public required Guid UmbraPage { get; init; }
}
