using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Dashboard;

namespace Tcms.Repository.UnitTests.Dashboard;

/// <summary>
/// The Java <c>HealthTileOrderTest</c>: which health tile the reader sees first, and the rule that no tile is drawn for a signal at zero. The ranking is a
/// property of the answer, and a client-side sort is the second copy of it; this is the only assertion that the tile list is ordered at all. No database,
/// no context: <see cref="DashboardService.Health"/> is a function from counts to tiles.
/// </summary>
[TestFixture]
public sealed class HealthTileOrderTests
{
    private static Dictionary<HealthSignal, int> Counts(params (HealthSignal Signal, int Count)[] counts) =>
        counts.ToDictionary(entry => entry.Signal, entry => entry.Count);

    private static string[] KeysOf(IEnumerable<DashboardTile> tiles) => [.. tiles.Select(tile => tile.Key)];

    [Test]
    public void Should_TileAnErrorAboveAWarningAboveAnInfo_When_TheCountsRunTheOtherWay()
    {
        // MEASURED in the Java: this alone stays green when the sort is deleted, because the three also happen to be declared in this order. The next test is why.
        var tiles = DashboardService.Health(Counts(
            (HealthSignal.UNLINKED, 156), (HealthSignal.STALE_APPROVAL, 40), (HealthSignal.OUTDATED_SPEC_CHANGED, 2)));

        Assert.That(KeysOf(tiles), Is.EqualTo(new[] { "OUTDATED_SPEC_CHANGED", "STALE_APPROVAL", "UNLINKED" }), "severity outranks count, or the loudest tile is merely the widest filter");
    }

    [Test]
    public void Should_NotFollowTheDeclarationOrder_When_AWorseSignalIsDeclaredLater()
    {
        var declared = HealthSignals.All.Select(entry => entry.Signal).ToList();
        Assert.That(
            declared.IndexOf(HealthSignal.UNLINKED),
            Is.LessThan(declared.IndexOf(HealthSignal.FAILING_REPEATEDLY)),
            "if UNLINKED stops being declared first this test stops testing anything");

        var tiles = DashboardService.Health(Counts((HealthSignal.UNLINKED, 156), (HealthSignal.FAILING_REPEATEDLY, 3)));

        Assert.That(KeysOf(tiles), Is.EqualTo(new[] { "FAILING_REPEATEDLY", "UNLINKED" }));
    }

    [Test]
    public void Should_TileTheBiggerCountFirst_When_TwoSignalsShareASeverity()
    {
        var tiles = DashboardService.Health(Counts((HealthSignal.OUTDATED_SPEC_CHANGED, 4), (HealthSignal.CONDITION_DRIFT, 61)));

        Assert.Multiple(() =>
        {
            Assert.That(tiles.Select(tile => tile.Severity), Has.All.EqualTo(HealthSignalSeverity.ERROR));
            Assert.That(KeysOf(tiles), Is.EqualTo(new[] { "CONDITION_DRIFT", "OUTDATED_SPEC_CHANGED" }));
        });
    }

    [Test]
    public void Should_NeverLiftATilePastAWorseOne_When_ItsCountIsHuge()
    {
        // By severity alone the two ERRORs tie and arrive in declaration order; by count alone STALE_APPROVAL leads. Only both keys give this answer.
        var tiles = DashboardService.Health(Counts(
            (HealthSignal.OUTDATED_SPEC_CHANGED, 1), (HealthSignal.CONDITION_DRIFT, 9), (HealthSignal.STALE_APPROVAL, 900)));

        Assert.That(KeysOf(tiles), Is.EqualTo(new[] { "CONDITION_DRIFT", "OUTDATED_SPEC_CHANGED", "STALE_APPROVAL" }));
    }

    [Test]
    public void Should_DrawNoTile_When_ASignalIsAtZero()
    {
        var tiles = DashboardService.Health(Counts((HealthSignal.CONDITION_DRIFT, 0), (HealthSignal.UNLINKED, 7)));

        Assert.That(KeysOf(tiles), Is.EqualTo(new[] { "UNLINKED" }), "health is an open-ended set of things that are wrong: 0 stale approvals is a filter that opens an empty grid");
    }

    [Test]
    public void Should_DrawNoTile_When_ASignalIsAbsentFromTheTally()
    {
        Assert.That(DashboardService.Health(new Dictionary<HealthSignal, int>()), Is.Empty, "absent and zero are the same 'none', and an absent key must not render every signal on every project");
    }

    [Test]
    public void Should_TileEveryRaisedSignalOnce_When_AllAreRaised()
    {
        var all = Enum.GetValues<HealthSignal>().ToDictionary(signal => signal, _ => 1);

        var tiles = DashboardService.Health(all);

        Assert.Multiple(() =>
        {
            Assert.That(tiles, Has.Count.EqualTo(Enum.GetValues<HealthSignal>().Length));
            Assert.That(KeysOf(tiles), Is.Unique);
            Assert.That(KeysOf(tiles), Is.EquivalentTo(Enum.GetValues<HealthSignal>().Select(signal => signal.ToString())));
            Assert.That(
                tiles.Select(tile => ((Dictionary<string, object>)tile.Filter)["healthSignal"]),
                Is.EqualTo(tiles.Select(tile => (object)new[] { tile.Key })),
                "a tile whose filter does not name its own signal drills into the wrong set");
            Assert.That(tiles.Select(tile => ((Dictionary<string, object>)tile.Filter).Count), Has.All.EqualTo(1));
        });
    }
}
