using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// Automation coverage, the thirty-day activity series and the check that every filter key a tile or segment emits is a query parameter the case list declares.
/// </summary>
public sealed partial class DashboardEndpointTests
{
    [Test]
    public async Task Automation_Should_LeaveNotAutomatableOutOfTheDivisor_When_CoverageIsComputed()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        var coverage = dashboard.AutomationCoverage;
        Assert.Multiple(() =>
        {
            Assert.That(coverage.Automated, Is.EqualTo(1));
            Assert.That(coverage.ToBeAutomated, Is.EqualTo(1));
            Assert.That(coverage.Manual, Is.EqualTo(3));
            Assert.That(coverage.NotAutomatable, Is.EqualTo(1));
            Assert.That(coverage.CoveragePercent, Is.EqualTo(20.0), "1 of (1 + 1 + 3): with the impossible case in the divisor it reads 16.7%, and marking another impossible would improve the number");
        });
    }

    [Test]
    public async Task Automation_Should_SumToTheLifecycleTotal_When_EveryCaseHasOneStatus()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        var coverage = dashboard.AutomationCoverage;
        Assert.That(
            coverage.Automated + coverage.ToBeAutomated + coverage.Manual + coverage.NotAutomatable,
            Is.EqualTo(DashboardPanels.Total(dashboard)),
            "two rollups of one set over two columns on one screen, and nothing on the page to say which is wrong when they disagree");
    }

    [Test]
    public async Task Activity_Should_BeThirtyConsecutiveDaysEndingToday_When_TheSeriesIsRead()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            DashboardPanels.Dates(dashboard),
            Is.EqualTo(DashboardPanels.ThirtyDaysEnding(world.Today)),
            "a chart drawn only from the days with activity compresses a quiet fortnight into no space and lies about the tempo");
    }

    [Test]
    public async Task Activity_Should_CarryNoApprovedSeries_When_TheSeriesIsRead()
    {
        var response = await Api.Dashboards(lead).ReadServedAsync(world.Banking, Cancellation);

        Assert.That(
            new ServedJson(ApiClient.Body(response)).ItemNamesIn("recentActivity"),
            Is.EquivalentTo(new[] { "date", "created", "modified" }),
            "WHEN THIS FAILS the review workflow has given approval a timestamp: add the series back to the contract, the SPA chart and here, together");
    }

    [Test]
    public async Task Activity_Should_BucketACreationOnItsOwnDay_When_TheCasesWereCreatedOnKnownDays()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(DashboardPanels.CreatedOn(dashboard, world.DaysAgo(3)), Is.EqualTo(2));
            Assert.That(DashboardPanels.CreatedOn(dashboard, world.DaysAgo(10)), Is.EqualTo(2));
            Assert.That(DashboardPanels.CreatedOn(dashboard, world.DaysAgo(0)), Is.EqualTo(1));
            Assert.That(dashboard.RecentActivity.Sum(point => point.Created), Is.EqualTo(DashboardWorld.LiveCaseCount - 1), "five of the six live cases were created inside the window; TC-8 was not");
        });
    }

    [Test]
    public async Task Activity_Should_NotCountVersionOneAsAModification_When_CasesWereJustCreated()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                dashboard.RecentActivity.Sum(point => point.Modified),
                Is.EqualTo(1),
                "eight v1 rows and two v2s; only the live case's v2 is a modification, or \"modified\" shadows \"created\" on every day nobody edited anything");
            Assert.That(DashboardPanels.ModifiedOn(dashboard, world.DaysAgo(2)), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Activity_Should_LeaveTheEditsOfADeletedCaseOutOfTheChart_When_TheCaseWasEditedInTheWindow()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            DashboardPanels.ModifiedOn(dashboard, world.DaysAgo(2)),
            Is.EqualTo(1),
            "only TC-1's edit: TC-6 is soft-deleted and carries a v2 on the same day, and an activity query written against the version table alone would have no reason to know");
    }

    [Test]
    public async Task FilterKeys_Should_BeDeclaredByTheCaseList_When_EveryTileAndSegmentIsRead()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);
        var declared = await ContractSchemas.QueryParametersOfAsync("/projects/{projectId}/cases", Cancellation);

        var emitted = dashboard.Lifecycle.Concat(dashboard.Health).Select(tile => tile.Filter)
            .Concat(dashboard.ByFeature.Concat(dashboard.ByOwner).SelectMany(bar => bar.Segments).Select(segment => segment.Filter))
            .SelectMany(DashboardPanels.FilterKeys)
            .Distinct()
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(emitted, Is.Not.Empty, "the dashboard emitted no filters at all, so this asserted nothing");
            Assert.That(
                emitted,
                Is.SubsetOf(declared),
                "an undeclared key is not rejected, it is IGNORED: the link opens an unfiltered superset under a heading that names the filter");
        });
    }
}
