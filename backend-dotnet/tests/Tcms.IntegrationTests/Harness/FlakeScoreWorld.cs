namespace Tcms.IntegrationTests.Harness;

/// <summary>What <see cref="FlakeScoreSeeder"/> staged, named as the Java <c>FlakeScoreTest</c> names it.</summary>
public sealed record FlakeScoreWorld
{
    public required ReportingProject Acme { get; init; }

    public required ReportingProject Umbra { get; init; }

    /// <summary>The oldest result's instant: 30 days before the host's clock, inside the 90-day window.</summary>
    public required DateTimeOffset Base { get; init; }

    /// <summary>Who makes a quarantine decision.</summary>
    public required Guid Quarantiner { get; init; }

    /// <summary>Alternates every run on one configuration at one version.</summary>
    public required Guid Flapper { get; init; }

    /// <summary>Passed every time.</summary>
    public required Guid Stable { get; init; }

    /// <summary>Pass, blocked, pass, blocked.</summary>
    public required Guid Interrupted { get; init; }

    /// <summary>Passed at v1, fails at v2.</summary>
    public required Guid Edited { get; init; }

    /// <summary>Passes on the default configuration, fails on Firefox.</summary>
    public required Guid BrowserSpecific { get; init; }

    /// <summary>Three results, two flips: below the evidence floor.</summary>
    public required Guid Thin { get; init; }

    /// <summary>Never executed.</summary>
    public required Guid Untouched { get; init; }

    /// <summary>Flaps, then soft-deleted.</summary>
    public required Guid Removed { get; init; }

    /// <summary>Umbra's only case.</summary>
    public required Guid Foreign { get; init; }
}
