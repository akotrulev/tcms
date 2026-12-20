namespace Tcms.IntegrationTests.Harness;

/// <summary>Two projects of ONE company, as the Java <c>SiblingProjectReadsTest</c> stages them.</summary>
public sealed record SiblingReadWorld
{
    /// <summary>The project every read is bounded to.</summary>
    public required ReportingProject Home { get; init; }

    /// <summary>Its sibling: row-level security passes its rows to the same session, so only the predicate keeps them apart.</summary>
    public required ReportingProject Sibling { get; init; }

    public required Guid HomeCase { get; init; }

    public required Guid SiblingCase { get; init; }

    public required Guid SiblingPage { get; init; }
}
