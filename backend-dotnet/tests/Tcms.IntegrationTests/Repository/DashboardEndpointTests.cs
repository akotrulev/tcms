using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>GET /projects/{projectId}/dashboard</c> — the project's landing page, in which every count is the entrance to the list behind it. Ported from
/// <c>backend/src/test/java/com/tcms/repository/DashboardEndpointTest.java</c>, one .NET group of tests per Java nested class (<c>Shape_</c>,
/// <c>Lifecycle_</c>, <c>Health_</c>, <c>Feature_</c>, <c>Owner_</c>, <c>Automation_</c>, <c>Activity_</c>, <c>FilterKeys_</c>), a partial class with one file for
/// each family.
/// </summary>
/// <remarks>
/// <para>
/// The failures the Java class exists to catch, none of which throw: a tile whose count and whose link disagree (so every count is asserted against the case list
/// called with the tile's own filter, <see cref="DashboardDrill"/>, never against a literal); a filter key the case list does not bind (Spring ignores it, and the
/// link opens everyone's cases under one person's name); an empty "Needs attention" panel read as "nothing needs attention" (<c>healthComputedAt</c> must be null while
/// nothing writes <c>case_health</c>); a lifecycle status vanishing at zero; a feature breakdown that double-counts or mixes vocabularies; automation coverage
/// denominated against everything; every creation counted as a modification.
/// </para>
/// <para>
/// <c>BothBackends</c>: the Java answers it and is the proof the assertions are right; the .NET answers <c>501</c> until B8, so every test but the anonymous one
/// is red on the typed read's status check. Each test seeds two new companies (<see cref="DashboardSeeder"/>) where the Java reused two and cleared
/// <c>case_health</c> before each test, so the arms that are about an empty <c>case_health</c> cannot pass or fail on test order. The fixture's days are counted
/// from the target's own clock. Expected counts are the Java test's literals.
/// </para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed partial class DashboardEndpointTests : BothBackendsTest
{
    private DashboardWorld world = null!;
    private string lead = string.Empty;
    private string noGrant = string.Empty;
    private string admin = string.Empty;

    [SetUp]
    public async Task SeedTheTwoCompanies()
    {
        world = await new DashboardSeeder(Seed).SeedAsync(TargetNow, Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        noGrant = await IssuedSessionAsync(world.NoGrant, world.Acme);
        admin = await IssuedSessionAsync(world.Admin, world.Acme);
    }

    [Test]
    public async Task Shape_Should_CarryEveryRequiredField_When_TheDashboardIsRead()
    {
        var response = await Api.Dashboards(lead).ReadServedAsync(world.Banking, Cancellation);

        Assert.That(
            new ServedJson(ApiClient.Body(response)).Names(),
            Is.SupersetOf(new[] { "generatedAt", "lifecycle", "health", "healthComputedAt", "byFeature", "byOwner", "byLastRun", "automationCoverage", "recentActivity" }),
            $"RepositoryDashboard's required members, as served: {response.StatusCode}");
    }

    [Test]
    public async Task Shape_Should_CountNothingOfASiblingProject_When_TheCallerIsGrantedOnlyOne()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            DashboardPanels.Total(dashboard),
            Is.EqualTo(DashboardWorld.LiveCaseCount),
            "TC-20 lives in the sibling project and must not be counted: row-level security and the company filter both pass it, only the project predicate keeps it out");
    }

    [Test]
    public async Task Shape_Should_AnswerNotFound_When_TheMemberHoldsNoProjectGrant()
    {
        var response = await Api.Dashboards(noGrant).ReadRawAsync(world.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "404, not an empty dashboard");
    }

    [Test]
    public async Task Shape_Should_AnswerNotFoundAndNeverForbidden_When_TheProjectIsAnotherClients()
    {
        var response = await Api.Dashboards(lead).ReadRawAsync(world.UmbraBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "403 would confirm the id names something real: the path an oracle for another client's project ids");
    }

    [Test]
    public async Task Shape_Should_RenderZeros_When_TheProjectHasNoSuites()
    {
        var dashboard = await Api.Dashboards(admin).ReadAsync(world.Empty, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(dashboard.Lifecycle, Has.Count.EqualTo(4));
            Assert.That(DashboardPanels.Total(dashboard), Is.Zero);
            Assert.That(dashboard.ByFeature, Is.Empty);
            Assert.That(dashboard.ByOwner, Is.Empty);
            Assert.That(dashboard.RecentActivity, Has.Count.EqualTo(30), "the SPA draws the axis from the first and last point: an empty array is a chart with no axis");
            Assert.That(dashboard.AutomationCoverage.CoveragePercent, Is.Zero, "no automatable case means no coverage figure — 0, never a division by zero");
        });
    }

    [Test]
    public async Task Shape_Should_AnswerUnauthorized_When_TheCallerIsAnonymous()
    {
        var response = await Api.Dashboards(string.Empty).ReadRawAsync(world.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Lifecycle_Should_TileEveryStatus_When_ThreeOfTheFourAreEmpty()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            DashboardPanels.Keys(dashboard.Lifecycle),
            Is.EqualTo(new[] { "DRAFT", "IN_REVIEW", "APPROVED", "DEPRECATED" }),
            "unlike the case list's facets, the zero here is the information: \"0 approved\" is what a lead needs to see, and a panel that dropped it would look complete");
    }

    [Test]
    public async Task Lifecycle_Should_CountWhatTheCaseListReturns_When_EachTilesOwnFilterIsFollowed()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        var drill = await new DashboardDrill(Api.Cases(lead), world.Banking).TilesAsync(dashboard.Lifecycle, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(drill.Checked, Is.EqualTo(4), "every tile was followed");
            Assert.That(drill.Disagreements, Is.Empty, "a tile is a link into the case list: its number and the grid behind it must be the same query");
        });
    }

    [Test]
    public async Task Lifecycle_Should_CountNeitherADeletedCaseNorOneInADeletedSuite_When_TheTilesAreAdded()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            DashboardPanels.Total(dashboard),
            Is.EqualTo(DashboardWorld.LiveCaseCount),
            "TC-6 is deleted and TC-7 is live inside a deleted folder; the agreement that would break first if this endpoint grew a predicate of its own");
    }

    [Test]
    public async Task Lifecycle_Should_CarryTheEnumConstantAndNoDisplayText_When_ATileIsRead()
    {
        var response = await Api.Dashboards(lead).ReadServedAsync(world.Banking, Cancellation);
        var dashboard = ApiClient.Deserialize<RepositoryDashboard>(response);

        var draft = DashboardPanels.Tile(dashboard.Lifecycle, "DRAFT");

        Assert.Multiple(() =>
        {
            Assert.That(draft.Severity, Is.EqualTo(HealthSignalSeverity.NEUTRAL));
            Assert.That(
                new ServedJson(ApiClient.Body(response)).NamesOfItemKeyedIn("lifecycle", "DRAFT"),
                Does.Not.Contain("label"),
                "a tile labels itself from its key, client-side: the field being absent is the only form that fails if somebody re-adds one");
        });
    }

    [Test]
    public async Task Health_Should_TileNoSignal_When_NothingHasWrittenCaseHealth()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(dashboard.Health, Is.Empty, "WHEN THIS FAILS something now computes health: assert the real signals rather than deleting the panel");
    }

    [Test]
    public async Task Health_Should_BeNullWhenComputed_When_NothingHasWrittenCaseHealth()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            dashboard.HealthComputedAt,
            Is.Null,
            "an empty panel with no writer is a claim that nothing needs attention, and null is \"nobody has looked\": a timestamp here would assert a measurement that never happened");
    }
}
