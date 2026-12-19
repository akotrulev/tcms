using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// The by-feature, by-last-run and by-owner breakdowns. A breakdown is deliberately not a partition: Feature is the one multi-valued dimension, so a case in two
/// features is in two bars. Every segment is followed to the case list, because by-owner once emitted a key the list did not bind and opened everyone's cases under
/// one person's name.
/// </summary>
public sealed partial class DashboardEndpointTests
{
    [Test]
    public async Task Feature_Should_CountACaseInBothBars_When_ItCarriesTwoFeatures()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(DashboardPanels.BarTotal(dashboard.ByFeature, world.FeaturePayments), Is.EqualTo(2));
            Assert.That(DashboardPanels.BarTotal(dashboard.ByFeature, world.FeatureRefunds), Is.EqualTo(1), "TC-1 covers Payments and Refunds, so the bars over-sum: the panel working, not a defect");
        });
    }

    [Test]
    public async Task Feature_Should_SegmentByOutcomeAndCountNeverRunAsASegment_When_OneCaseFailed()
    {
        await Seed.CaseHealthResultAsync(world.Acme, world.Banking, world.Case("tc1"), "FAILED", Cancellation);

        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        var bar = DashboardPanels.Bar(dashboard.ByLastRun, world.FeaturePayments);
        Assert.Multiple(() =>
        {
            Assert.That(
                DashboardPanels.SegmentKeys(bar),
                Is.EquivalentTo(new[] { "FAILED", "NEVER_RUN" }),
                "the literal NEVER_RUN sits beside the StatusKind constants: it is not an outcome, so it is not an enum member either");
            Assert.That(DashboardPanels.Segment(bar, "FAILED").Count, Is.EqualTo(1));
            Assert.That(
                DashboardPanels.Segment(bar, "NEVER_RUN").Count,
                Is.EqualTo(1),
                "derived by subtraction, because a case with no case_health row is not reachable by grouping on a column that is not there");
            Assert.That(
                DashboardPanels.BarTotal(bar),
                Is.EqualTo(DashboardPanels.BarTotal(dashboard.ByFeature, world.FeaturePayments)),
                "the same denominator as byFeature: one segmentation of one set of cases");
        });
    }

    [Test]
    public async Task Feature_Should_ShowOneNeverRunSegment_When_NothingWasRun()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(DashboardPanels.SegmentKeys(DashboardPanels.Bar(dashboard.ByLastRun, world.FeatureRefunds)), Is.EqualTo(new[] { "NEVER_RUN" }));
    }

    [Test]
    public async Task Feature_Should_DrillToTheCasesItCounts_When_TheNeverRunSegmentIsFollowed()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        var segment = DashboardPanels.Segment(DashboardPanels.Bar(dashboard.ByLastRun, world.FeatureRefunds), "NEVER_RUN");

        Assert.Multiple(() =>
        {
            Assert.That(DashboardPanels.FilterValue(segment.Filter, "healthSignal"), Is.EqualTo("NEVER_EXECUTED"), "the one segment whose filter reproduces it: never-executed is a signal the case list binds");
            Assert.That(DashboardPanels.FilterValue(segment.Filter, "featureId"), Is.EqualTo(world.FeatureRefunds.ToString("D")));
        });
    }

    [Test]
    public async Task Feature_Should_BarOnlyFeatures_When_TheCaseAlsoCarriesATypeAndALevel()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            DashboardPanels.Labels(dashboard.ByFeature),
            Is.EquivalentTo(new[] { "Payments", "Payments › Refunds" }),
            "case_classification holds all three dimensions: a query bounded only by the case set silently bars \"Functional\" and \"API\" beside the features");
    }

    [Test]
    public async Task Feature_Should_LabelANestedFeatureByItsPath_When_TheBarsAreRead()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(DashboardPanels.Labels(dashboard.ByFeature), Does.Contain("Payments › Refunds"), "two features called Refunds under different parents would otherwise render as identical bars");
    }

    [Test]
    public async Task Feature_Should_CountWhatTheCaseListReturns_When_EachSegmentsOwnFilterIsFollowed()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        var drill = await new DashboardDrill(Api.Cases(lead), world.Banking).BarsAsync(dashboard.ByFeature, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(drill.Checked, Is.Positive, "a panel with no segments would pass without asserting anything");
            Assert.That(drill.Disagreements, Is.Empty);
        });
    }

    [Test]
    public async Task Feature_Should_KeepItsLabelAndShedSegmentPresentation_When_TheBarsAreRead()
    {
        var response = await Api.Dashboards(lead).ReadServedAsync(world.Banking, Cancellation);
        var dashboard = ApiClient.Deserialize<RepositoryDashboard>(response);

        var bar = dashboard.ByFeature[0];

        Assert.Multiple(() =>
        {
            Assert.That(bar.Label, Is.Not.Empty, "a bar's label is data — a classification path or a person's name in this company, which no client can resolve");
            Assert.That(
                new[] { "DRAFT", "IN_REVIEW", "APPROVED", "DEPRECATED" },
                Does.Contain(bar.Segments[0].Key),
                "a segment's key is a lifecycle status");
            Assert.That(
                new ServedJson(ApiClient.Body(response)).NestedItemNamesIn("byFeature", "segments"),
                Is.EquivalentTo(new[] { "key", "count", "filter" }),
                "no label and no colour: presentation for a closed enum does not travel, the client colours from the key");
        });
    }

    [Test]
    public async Task Owner_Should_CountWhatTheCaseListReturns_When_EachSegmentsOwnFilterIsFollowed()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        var drill = await new DashboardDrill(Api.Cases(lead), world.Banking).BarsAsync(dashboard.ByOwner, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(drill.Checked, Is.Positive, "a panel with no segments would pass without asserting anything");
            Assert.That(
                drill.Disagreements,
                Is.Empty,
                "the defect this slice found: the segments emitted ownerId, the list did not bind it, and the link opened everyone's cases under one person's name with a correct number above it");
        });
    }

    [Test]
    public async Task Owner_Should_LabelEachBarWithTheNameInThisCompany_When_TheOwnersAreRead()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            DashboardPanels.Labels(dashboard.ByOwner),
            Is.EquivalentTo(new[] { "L. Lead (Acme)", "Ana Author (Acme)" }),
            "the membership's display name wins over the account's canonical one: the same person is labelled separately per client");
    }

    [Test]
    public async Task Owner_Should_OrderTheBarsBiggestFirst_When_TheOwnersAreRead()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            DashboardPanels.Labels(dashboard.ByOwner),
            Is.EqualTo(new[] { "L. Lead (Acme)", "Ana Author (Acme)" }),
            "the lead owns four live cases and Ana one: hash order reshuffles between requests over unchanged data, which reads as the numbers moving");
    }

    [Test]
    public async Task Owner_Should_BarNoUnownedCase_When_ACaseHasNoOwner()
    {
        var dashboard = await Api.Dashboards(lead).ReadAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            dashboard.ByOwner.Sum(DashboardPanels.BarTotal),
            Is.EqualTo(DashboardPanels.Total(dashboard) - 1),
            "TC-3 is unowned, so the bars fall one short of the tiles: an \"unassigned\" bar would be the one whose own link could not reproduce it");
    }
}
