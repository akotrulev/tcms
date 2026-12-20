using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class CaseListEndpointTests
{
    [Test]
    public async Task Filters_Should_NarrowToTheTaggedCases_When_OneTagIsGiven()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("tag", "smoke")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items.Select(item => item.Key), Is.EquivalentTo(new[] { "TC-1", "TC-5", "TC-8" }));
    }

    [Test]
    public async Task Filters_Should_IntersectRatherThanUnite_When_TwoTagsAreGiven()
    {
        var page = await Api.Cases(lead).ListAsync(
            world.Banking, CaseQuery.Of(("tag", "smoke"), ("tag", "regression")), HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.Key),
            Is.EqualTo(new[] { "TC-1" }),
            "a second chip narrows a grid where a second rule widens a collection; under OR this answers three rows");
    }

    [Test]
    public async Task Filters_Should_MatchNothingNotFail_When_TheTagIsUsedByNobody()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("tag", "nobody-uses-this")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items, Is.Empty, "a tag is free text with no vocabulary to check: a typo and an unused tag are the same request");
    }

    [Test]
    public async Task Filters_Should_ReturnOnlyTheUnfiled_When_UnfiledIsTrue()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("unfiled", "true")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items.Select(item => item.Key), Is.EqualTo(new[] { "TC-8" }));
    }

    [Test]
    public async Task Filters_Should_IgnoreUnfiled_When_ASuiteIsNamedBesideIt()
    {
        var page = await Api.Cases(lead).ListAsync(
            world.Banking, CaseQuery.Of(("suiteId", world.Refunds.ToString()), ("unfiled", "true")), HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.Key),
            Is.EquivalentTo(new[] { "TC-1", "TC-2", "TC-3", "TC-10" }),
            "the pair is unsatisfiable and refusing it would break the rail's own 'clear the filter': the suite's membership, as though unfiled had not been sent");
    }

    [Test]
    public async Task Filters_Should_Compose_When_AnUnfiledCaseCarriesTheTag()
    {
        var page = await Api.Cases(lead).ListAsync(
            world.Banking, CaseQuery.Of(("unfiled", "true"), ("tag", "smoke")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items.Select(item => item.Key), Is.EqualTo(new[] { "TC-8" }));
    }

    [Test]
    public async Task Filters_Should_MatchNothing_When_TheUnfiledCaseLacksTheTag()
    {
        var page = await Api.Cases(lead).ListAsync(
            world.Banking, CaseQuery.Of(("unfiled", "true"), ("tag", "regression")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items, Is.Empty, "TC-8 carries smoke and not regression");
    }

    [TestCase("TC-1", "TC-1", TestName = "Filters_Should_LookTheKeyUpExactly_When_TheTermIsTC1")]
    [TestCase("tc_10", "TC-10", TestName = "Filters_Should_LookTheKeyUpCaseInsensitively_When_TheTermIsTc_10")]
    public async Task Filters_Should_ShortCircuitToAnExactLookup_When_TheTermIsACaseKey(string term, string expectedKey)
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("q", term)), HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.Key),
            Is.EqualTo(new[] { expectedKey }),
            "never a substring (TC-1 as text would also return TC-10), and the underscore spelling arrives pasted from a ticket as often as typed");
    }

    [TestCase("TC-9999", TestName = "Filters_Should_ReturnNothing_When_TheKeyCannotExist")]
    [TestCase("TC-99999999999999999999999999", TestName = "Filters_Should_ReturnNothingNotRaise_When_TheKeyIsLargerThanABigint")]
    public async Task Filters_Should_ReturnNothingRatherThanEverything_When_TheKeyCannotNameARow(string term)
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("q", term)), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items, Is.Empty);
    }

    [Test]
    public async Task Filters_Should_SearchTitleAndDescription_When_TheTermIsFreeText()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("q", "refund")), HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.Key),
            Is.EqualTo(new[] { "TC-1", "TC-2", "TC-3", "TC-4", "TC-5" }),
            "TC-5's title says nothing about refunds; its description does, and the contract asks for both");
    }

    [Test]
    public async Task Filters_Should_IgnoreCase_When_TheTermIsFreeText()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("q", "REFUND")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items, Has.Count.EqualTo(5));
    }

    [TestCase("100%", TestName = "Filters_Should_SearchForAPercentSign_When_TheTermIs100Percent")]
    [TestCase("%", TestName = "Filters_Should_SearchForAPercentSign_When_TheTermIsAloneAPercent")]
    public async Task Filters_Should_TreatAPercentSignAsLiteral_When_ItIsTyped(string term)
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("q", term)), HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.Key),
            Is.EqualTo(new[] { "TC-10" }),
            "unescaped, `100%` becomes the pattern %100%% and a bare % matches every row: one result against all results on a single keystroke");
    }

    [Test]
    public async Task Filters_Should_TreatAnUnderscoreAsLiteral_When_ItIsTyped()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("q", "_")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items, Is.Empty, "unescaped, `_` is the single-character wildcard and matches every title; no title carries an underscore");
    }

    [Test]
    public async Task Filters_Should_ResolveTheSuitesMembershipNotJustWhatIsFiled_When_ASuiteIsFiledInDirectly()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("suiteId", world.Partial.ToString())), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items.Select(item => item.Key), Is.EqualTo(new[] { "TC-4" }), "what is filed here");
    }

    [Test]
    public async Task Filters_Should_ListWhatASuiteClaimsByTag_When_NothingIsFiledInIt()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("suiteId", world.Payments.ToString())), HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.Key),
            Is.EquivalentTo(new[] { "TC-1", "TC-5", "TC-8" }),
            "Payments files nothing and claims `smoke`; a `suite_id IN (…)` filter answers empty here while the rail says three");
    }

    [Test]
    public async Task Filters_Should_ReturnNothing_When_TheSuiteIsSoftDeleted()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("suiteId", world.RetiredSuite.ToString())), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items, Is.Empty);
    }

    [Test]
    public async Task Filters_Should_ReturnNothing_When_TheSuiteDoesNotExist()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("suiteId", Ids.NewId().ToString())), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items, Is.Empty);
    }

    [Test]
    public async Task Filters_Should_IncludeDescendantFeatures_When_TheParentIsPicked()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("featureId", world.FeaturePayments.ToString())), HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.Key),
            Is.EqualTo(new[] { "TC-1", "TC-2", "TC-3" }),
            "TC-2 is classified on the parent, TC-1 and TC-3 on the child: cases are classified on leaves, so a non-recursive filter shows nothing");
    }

    [Test]
    public async Task Filters_Should_ReturnTheChildsCasesOnly_When_TheChildIsPicked()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("featureId", world.FeatureRefunds.ToString())), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items.Select(item => item.Key), Is.EqualTo(new[] { "TC-1", "TC-3" }));
    }

    [Test]
    public async Task Filters_Should_ServeACaseOnce_When_ItCarriesThreeFeatures()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("featureId", world.FeaturePayments.ToString())), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Items.Select(item => item.Key), Is.Unique, "an EXISTS and not a join: joined, TC-1 appears once per matching classification row");
            Assert.That(page.Total, Is.EqualTo(3));
        });
    }

    [Test]
    public async Task Filters_Should_MatchNothing_When_TheFeatureValueIsRetired()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("featureId", world.FeatureRetired.ToString())), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items, Is.Empty);
    }

    [Test]
    public async Task Filters_Should_MatchNothing_When_AValueIsPassedToTheWrongDimension()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("testTypeId", world.FeatureRefunds.ToString())), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items, Is.Empty, "the three parameters are separate because the dimensions are: a Feature value passed as testTypeId must not work");
    }

    [Test]
    public async Task Filters_Should_NarrowByLifecycleStatus_When_OneIsGiven()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("lifecycleStatus", "APPROVED")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items.Select(item => item.Key), Is.EqualTo(new[] { "TC-1", "TC-4" }));
    }

    [Test]
    public async Task Filters_Should_WidenTheResult_When_ASecondValueOfOneFilterIsGiven()
    {
        var page = await Api.Cases(lead).ListAsync(
            world.Banking, CaseQuery.Of(("lifecycleStatus", "APPROVED"), ("lifecycleStatus", "IN_REVIEW")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items.Select(item => item.Key), Is.EqualTo(new[] { "TC-1", "TC-3", "TC-4" }), "selecting a second chip must widen the result, never narrow it");
    }

    [Test]
    public async Task Filters_Should_NarrowByAutomationStatus_When_OneIsGiven()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("automationStatus", "AUTOMATED")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items.Select(item => item.Key), Is.EqualTo(new[] { "TC-1" }));
    }

    [Test]
    public async Task Filters_Should_NarrowByPriority_When_OneIsGiven()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("priority", "LOW")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items.Select(item => item.Key), Is.EqualTo(new[] { "TC-2", "TC-10" }));
    }

    [Test]
    public async Task Filters_Should_IntersectDifferentFilters_When_TwoAreGiven()
    {
        var page = await Api.Cases(lead).ListAsync(
            world.Banking, CaseQuery.Of(("automationStatus", "MANUAL"), ("suiteId", world.Refunds.ToString())), HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.Key),
            Is.EqualTo(new[] { "TC-2" }),
            "MANUAL alone gives TC-2, TC-4 and TC-5; the suite's membership alone TC-2 and TC-3: only the intersection may come back");
    }

    [Test]
    public async Task Filters_Should_RefuseAnUnparseableEnumValue_When_ItIsNotAStatus()
    {
        var response = await Api.Cases(lead).ListRawAsync(world.Banking, CaseQuery.Of(("lifecycleStatus", "NOT_A_STATUS")), Cancellation);

        Assert.That(
            response.StatusCode,
            Is.EqualTo(HttpStatusCode.BadRequest),
            "never a silently dropped filter: that serves the project's entire list under a heading claiming it is narrowed");
    }

    [TestCase("NEVER_EXECUTED", TestName = "Filters_Should_MatchNothing_When_TheHealthSignalIsNeverExecuted")]
    [TestCase("ORPHANED", TestName = "Filters_Should_MatchNothing_When_TheHealthSignalIsOrphaned")]
    public async Task Filters_Should_MatchNothing_When_ASignalIsAskedForAndNoneHasBeenComputed(string signal)
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("healthSignal", signal)), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Items, Is.Empty);
            Assert.That(page.Total, Is.Zero, "case_health is empty because nothing in this fixture writes it: literally correct, not a stub");
        });
    }

    [Test]
    public async Task Filters_Should_MatchNothing_When_NoExecutionHasEverRunInTheRelease()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("releaseVersion", "4.3.0")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items, Is.Empty, "an ignored parameter would return the whole project labelled 'executed in 4.3.0': the response asserting what the data never said");
    }
}
