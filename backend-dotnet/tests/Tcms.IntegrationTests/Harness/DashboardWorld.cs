namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The ids of <see cref="DashboardSeeder"/>'s fixture: Acme's three projects (<see cref="Banking"/> granted to <see cref="Lead"/>, a sibling it is not
/// granted, one with no suites), Umbra's, the four members, the two features and the cases by Java's marker.
/// </summary>
public sealed record DashboardWorld(
    Guid Acme,
    Guid Umbra,
    Guid Banking,
    Guid Mobile,
    Guid Empty,
    Guid UmbraBanking,
    Guid Lead,
    Guid NoGrant,
    Guid Admin,
    Guid Ana,
    Guid FeaturePayments,
    Guid FeatureRefunds,
    IReadOnlyDictionary<string, Guid> Cases,
    DateOnly Today)
{
    /// <summary>The live, reachable cases of <see cref="Banking"/>: six, because tc8 is live and merely old.</summary>
    public const int LiveCaseCount = 6;

    public Guid Case(string marker) => Cases[marker];

    /// <summary>The UTC day <paramref name="days"/> before the day the fixture was dated from.</summary>
    public DateOnly DaysAgo(int days) => Today.AddDays(-days);
}
