using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class CaseListEndpointTests
{
    [Test]
    public async Task Ordering_Should_BeNumeric_When_TheKeysReachTen()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.Key),
            Is.EqualTo(new[] { "TC-1", "TC-2", "TC-3", "TC-4", "TC-5", "TC-8", "TC-10" }),
            "ordering on the text key gives TC-1, TC-10, TC-2…: sorted-looking and wrong until a company writes its tenth case");
    }

    [Test]
    public async Task Ordering_Should_SortPriorityByUrgencyNotAlphabetically_When_Ascending()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("sort", "priority,asc")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                page.Items.Select(item => item.Priority.ToString()),
                Is.EqualTo(new[] { "CRITICAL", "HIGH", "MEDIUM", "MEDIUM", "MEDIUM", "LOW", "LOW" }),
                "as text this reads CRITICAL, HIGH, LOW, LOW, MEDIUM, MEDIUM: every value plausible, the two least urgent cases at the top");
            Assert.That(
                page.Items.Select(item => item.Key),
                Is.EqualTo(new[] { "TC-1", "TC-4", "TC-3", "TC-5", "TC-8", "TC-2", "TC-10" }),
                "ties break on keySeq: rows written in the opposite order to their key sequence, so a missing tie-breaker shows");
        });
    }

    [Test]
    public async Task Ordering_Should_ReverseTheMeaningNotTheSpelling_When_Descending()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("sort", "priority,desc")), HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.Priority.ToString()),
            Is.EqualTo(new[] { "LOW", "LOW", "MEDIUM", "MEDIUM", "MEDIUM", "HIGH", "CRITICAL" }));
    }

    [Test]
    public async Task Ordering_Should_SortSuiteNameThroughTheFolder_When_TheUnfiledCaseHasNone()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("sort", "suiteName,asc")), HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.SuiteName),
            Is.EqualTo(new string?[] { "Checkout", "Partial refunds", "Refunds", "Refunds", "Refunds", "Refunds", null }),
            "the unfiled case sorts last and carries a null name: Postgres orders NULL last ascending, where a case in no folder belongs");
    }

    [TestCase("owner,asc", TestName = "Ordering_Should_FallBackToKeySequence_When_TheFieldIsOwner")]
    [TestCase("companyId,asc", TestName = "Ordering_Should_FallBackToKeySequence_When_TheFieldIsCompanyId")]
    public async Task Ordering_Should_FallBackToKeySequenceRatherThanFail_When_TheFieldIsNotSortable(string sort)
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("sort", sort)), HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.Key),
            Is.EqualTo(new[] { "TC-1", "TC-2", "TC-3", "TC-4", "TC-5", "TC-8", "TC-10" }),
            "an attribute that exists on the entity is still not sortable: the allow-list is what stops user input naming a column");
    }

    [Test]
    public async Task Ordering_Should_ReturnDisjointSlicesAndATotalThatOutlivesThePage_When_Paged()
    {
        var first = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("page", "0"), ("size", "2")), HttpStatusCode.OK, Cancellation);
        var second = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("page", "1"), ("size", "2")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.Items.Select(item => item.Key), Is.EqualTo(new[] { "TC-1", "TC-2" }));
            Assert.That(second.Items.Select(item => item.Key), Is.EqualTo(new[] { "TC-3", "TC-4" }));
            Assert.That(first.Total, Is.EqualTo(7), "the total counts matching cases, not returned ones");
            Assert.That(first.Page, Is.Zero);
            Assert.That(first.Size, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Ordering_Should_ClampTheSizeToTheMaximumAndSaySo_When_TheSizeIsTooLarge()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("size", "100000")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Size, Is.EqualTo(200), "clamped, not refused, and reported: a client that asked for 1000 must not conclude the project has 200 cases");
    }

    [Test]
    public async Task Ordering_Should_ClampANegativePageToZero_When_ThePageIsBelowTheFirst()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("page", "-4")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Page, Is.Zero);
    }

    [Test]
    public async Task Ordering_Should_AnswerAnEmptyPageNotAnError_When_ThePageIsPastTheEnd()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("page", "9"), ("size", "2")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Items, Is.Empty);
            Assert.That(page.Total, Is.EqualTo(7));
        });
    }
}
