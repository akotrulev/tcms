namespace Tcms.IntegrationTests.Harness;

/// <summary>What <see cref="FailingRepeatedlySeeder"/> staged, named as the Java <c>FailingRepeatedlyTest</c> names it.</summary>
public sealed record FailingRepeatedlyWorld
{
    public required ReportingProject Acme { get; init; }

    public required ReportingProject Umbra { get; init; }

    /// <summary>Four runs, oldest first: a case appears at most once per run.</summary>
    public required IReadOnlyList<Guid> Runs { get; init; }

    /// <summary>Failed the last three.</summary>
    public required Guid Thrice { get; init; }

    /// <summary>Failed twice and has only ever been run twice.</summary>
    public required Guid Twice { get; init; }

    /// <summary>Failed, failed, then passed.</summary>
    public required Guid Recovered { get; init; }

    /// <summary>Blocked three times running.</summary>
    public required Guid Blocked { get; init; }

    /// <summary>Passed long ago, then failed the last three.</summary>
    public required Guid Deep { get; init; }

    /// <summary>Never executed.</summary>
    public required Guid Untouched { get; init; }

    /// <summary>Failed three times, then soft-deleted.</summary>
    public required Guid Removed { get; init; }

    /// <summary>Umbra's only case.</summary>
    public required Guid Foreign { get; init; }
}
