using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// The fractional rank: a midpoint always exists, a respace bounds its growth and keeps the order, and a neighbour that cannot be one
/// is refused. Ports the Java <c>tracker.board.RankServiceTest</c> (plan 030 Q2).
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class RankServiceTests : DotnetOnlyTest
{
    /// <summary>More placements against one neighbour than it takes to reach the respace.</summary>
    private const int Squeezes = 40;

    private Guid company;
    private Guid alpha;
    private RankFlow ranks = null!;
    private IssueRows issues = null!;
    private IssueRows otherIssues = null!;
    private TrackerProbe rows = null!;

    [SetUp]
    public async Task SeedTheProjects()
    {
        company = await Seed.TrackerCompanyAsync(Cancellation);
        alpha = await Seed.TrackerProjectAsync(company, "RNK", "Rank Project", Cancellation);
        var beta = await Seed.TrackerProjectAsync(company, "RNKB", "Other Rank Project", Cancellation);
        var manager = await Seed.TrackerMemberAsync(company, "Paula Manager", RoleIds.ProjectManager, [alpha, beta], Cancellation);
        rows = new TrackerProbe(Postgres.OwnerConnectionString);
        issues = new IssueRows(Seed, company, alpha, "RNK", Cancellation);
        otherIssues = new IssueRows(Seed, company, beta, "RNKB", Cancellation);
        ranks = new RankFlow(new TrackerServices(App, company), rows, issues, company, alpha, manager, Cancellation);
    }

    private Task<IReadOnlyList<string>> OrderAsync() => rows.RankedKeysAsync(company, alpha, Cancellation);

    private Task<decimal> RankOfAsync(string key) => rows.RankOfAsync(company, key, Cancellation);

    [Test]
    public async Task Should_NeverCollideNorReSort_When_SqueezedAgainstOneNeighbourFortyTimes()
    {
        var top = await issues.TaskAsync("top");
        var bottom = await issues.TaskAsync("bottom");

        var run = await ranks.SqueezeAsync(top, bottom, Squeezes);

        var stored = await rows.RanksAsync(company, alpha, Cancellation);
        var order = await OrderAsync();
        Assert.Multiple(() =>
        {
            Assert.That(stored, Is.Unique, "two equal ranks are ordered by nothing");
            Assert.That(order, Is.EqualTo(run.ExpectedOrder));
        });
    }

    [Test]
    public async Task Should_RespaceKeepTheOrderAndSaySo_When_TheRankRunsOutOfPrecision()
    {
        await issues.TaskAsync("top");
        var bottom = await issues.TaskAsync("bottom");

        var respace = await ranks.SqueezeUntilRespacedAsync(bottom, Squeezes);

        var stored = await rows.RanksAsync(company, alpha, Cancellation);
        var order = await OrderAsync();
        Assert.Multiple(() =>
        {
            Assert.That(respace.Result.Rebalanced, Is.True);
            Assert.That(stored, Has.None.Contains("."), "the respace hands every row a whole number back");
            Assert.That(order, Is.EqualTo(respace.ExpectedOrder), "a respace preserves the order");
            Assert.That(
                decimal.TryParse(respace.Result.Rank, System.Globalization.CultureInfo.InvariantCulture, out _),
                Is.True,
                "the placement still happened");
        });
    }

    [Test]
    public async Task Should_PutItAboveEverything_When_PlacedBeforeTheFirstRow()
    {
        var first = await issues.TaskAsync("first");
        await issues.TaskAsync("second");
        var moved = await issues.TaskAsync("moved");

        var result = await ranks.PlacedAsync(moved, null, first);

        var firstRank = await RankOfAsync(first);
        var order = await OrderAsync();
        Assert.Multiple(() =>
        {
            Assert.That(decimal.Parse(result.Rank, System.Globalization.CultureInfo.InvariantCulture), Is.LessThan(firstRank));
            Assert.That(order.Take(2), Is.EqualTo(new[] { moved, first }));
        });
    }

    [Test]
    public async Task Should_PutItAtTheBottom_When_PlacedAfterTheLastRow()
    {
        await issues.TaskAsync("first");
        var last = await issues.TaskAsync("last");
        var moved = await issues.TaskAsync("moved");

        var result = await ranks.PlacedAsync(moved, last, null);

        var lastRank = await RankOfAsync(last);
        var order = await OrderAsync();
        Assert.Multiple(() =>
        {
            Assert.That(decimal.Parse(result.Rank, System.Globalization.CultureInfo.InvariantCulture), Is.GreaterThan(lastRank));
            Assert.That(order.TakeLast(2), Is.EqualTo(new[] { last, moved }));
        });
    }

    [Test]
    public async Task Should_RefuseTheNeighbour_When_ItIsInAnotherProject()
    {
        var mine = await issues.TaskAsync("mine");
        var theirs = await otherIssues.TaskAsync("theirs");

        var errors = await ranks.RefusedAsync(mine, null, theirs);

        Assert.That(errors.Keys, Does.Contain("beforeKey"));
    }

    [Test]
    public async Task Should_RefuseThePlacement_When_BothNeighboursAreNamed()
    {
        var above = await issues.TaskAsync("above");
        var below = await issues.TaskAsync("below");
        var moved = await issues.TaskAsync("moved");

        var errors = await ranks.RefusedAsync(moved, above, below);

        Assert.That(errors, Is.Not.Empty);
    }

    [Test]
    public async Task Should_RefuseThePlacement_When_NeitherNeighbourIsNamed()
    {
        var moved = await issues.TaskAsync("moved");

        var errors = await ranks.RefusedAsync(moved, null, null);

        Assert.That(errors, Is.Not.Empty);
    }

    [Test]
    public async Task Should_RefuseThePlacement_When_TheIssueIsItsOwnNeighbour()
    {
        var moved = await issues.TaskAsync("moved");

        var errors = await ranks.RefusedAsync(moved, moved, null);

        Assert.That(errors, Is.Not.Empty);
    }

    [Test]
    public async Task Should_AlreadyBeRankedAtTheEnd_When_AnIssueIsNew()
    {
        var first = await issues.TaskAsync("first");
        var second = await issues.TaskAsync("second");

        var firstRank = await RankOfAsync(first);
        var secondRank = await RankOfAsync(second);
        var order = await OrderAsync();

        Assert.Multiple(() =>
        {
            Assert.That(secondRank, Is.GreaterThan(firstRank), "V5's trigger ranks it, not the service");
            Assert.That(order, Is.EqualTo(new[] { first, second }));
        });
    }
}
