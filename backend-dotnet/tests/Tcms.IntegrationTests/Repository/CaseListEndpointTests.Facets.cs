using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class CaseListEndpointTests
{
    [Test]
    public async Task Facets_Should_ServeAllFourGroupsInTheFilterBarsOrder_When_TheListIsRead()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Facets.Select(facet => facet.Key),
            Is.EqualTo(new[] { "lifecycleStatus", "automationStatus", "priority", "healthSignal" }));
    }

    [Test]
    public async Task Facets_Should_MatchTheUnfilteredRows_When_NothingIsFiltered()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(FacetCounts.Of(page, "lifecycleStatus", "APPROVED"), Is.EqualTo(2));
            Assert.That(
                FacetCounts.Of(page, "lifecycleStatus", "DRAFT"),
                Is.EqualTo(3),
                "TC-2, TC-5 and the unfiled TC-8: a chip promising 12 rows and delivering 9 is this class's own defect, so the unfiled row is in both or in neither");
            Assert.That(FacetCounts.Of(page, "priority", "MEDIUM"), Is.EqualTo(3));
            Assert.That(FacetCounts.Of(page, "automationStatus", "AUTOMATED"), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Facets_Should_BeCountedOverTheFilteredSet_When_ASuiteIsPicked()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("suiteId", world.Partial.ToString())), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Total, Is.EqualTo(1));
            Assert.That(FacetCounts.Of(page, "priority", "HIGH"), Is.EqualTo(1));
            Assert.That(
                FacetCounts.Of(page, "priority", "CRITICAL"),
                Is.Zero,
                "CRITICAL exists in the project and not in this suite, so it is absent: a chip offering 0 is a filter the user can select and get nothing from");
        });
    }

    [Test]
    public async Task Facets_Should_BeCountedOverTheFilteredSet_When_AnEnumFilterIsGiven()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Of(("priority", "LOW")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Total, Is.EqualTo(2));
            Assert.That(FacetCounts.Of(page, "lifecycleStatus", "DRAFT"), Is.EqualTo(1));
            Assert.That(FacetCounts.Of(page, "lifecycleStatus", "DEPRECATED"), Is.EqualTo(1));
            Assert.That(FacetCounts.Of(page, "lifecycleStatus", "APPROVED"), Is.Zero, "two cases are APPROVED in the project and neither is LOW");
            Assert.That(FacetCounts.Of(page, "automationStatus", "AUTOMATED"), Is.Zero, "TC-1 is the only AUTOMATED case and it is CRITICAL");
        });
    }

    [Test]
    public async Task Facets_Should_ServeTheHealthGroupWithNoValues_When_NothingHasBeenComputed()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Facets.Single(facet => facet.Key == "healthSignal").Values,
            Is.Empty,
            "nothing writes case_health, so every tally is zero and every zero is dropped; the group stays so the filter bar has something to bind");
    }

    [Test]
    public async Task Facets_Should_SumToTheTotal_When_EveryCaseHasOneLifecycleStatus()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Facets.Single(facet => facet.Key == "lifecycleStatus").Values.Sum(value => value.Count),
            Is.EqualTo(page.Total),
            "lifecycleStatus is NOT NULL, so its counts sum to the total; if the facet query and the page query drift apart this is what notices");
    }

    [Test]
    public async Task Owners_Should_BeNamedThroughTheActiveCompanysMembership_When_TheyHaveOne()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        var owner = page.Items.Single(item => item.Key == "TC-1").Owner;
        Assert.Multiple(() =>
        {
            Assert.That(owner!.DisplayName, Is.EqualTo("L. Lead (Acme)"), "the account's canonical name is Leonora Lead: resolving from app_user alone shows every client one string");
            Assert.That(owner.Email, Is.EqualTo(world.LeadEmail));
            Assert.That(owner.Id, Is.EqualTo(world.Lead));
        });
    }

    [Test]
    public async Task Owners_Should_FallBackToTheAccountsCanonicalName_When_TheOwnerHoldsNoMembership()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Single(item => item.Key == "TC-4").Owner!.DisplayName,
            Is.EqualTo("Fenwick Former"),
            "authored cases stay when somebody leaves, and a blank owner column reads as data loss");
    }

    [Test]
    public async Task Owners_Should_BeListedWithANullOwner_When_TheCaseHasNone()
    {
        var response = await Api.Cases(lead).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(
            new ServedJson(response.Content!).NullNamesOfItemKeyedIn("items", "TC-3"),
            Does.Contain("owner"),
            "present and null so the SPA reads one shape either way: hiding the row loses a case, inventing an 'Unassigned' user puts a person on the wire nothing can resolve");
    }

    [Test]
    public async Task Owners_Should_ServeNothingElseAboutTheAccount_When_AnOwnerIsNamed()
    {
        var response = await Api.Cases(lead).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(
            new ServedJson(response.Content!).NamesOfMemberOfItemKeyedIn("items", "TC-1", "owner"),
            Does.Not.Contain("passwordHash").And.Not.Contain("status").And.Not.Contain("permissionVersion").And.Not.Contain("lastLoginAt"));
    }

    [Test]
    public async Task Authorship_Should_NameTheAuthorNotTheOwner_When_TheTwoDiffer()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        var row = page.Items.Single(item => item.Key == "TC-1");
        Assert.Multiple(() =>
        {
            Assert.That(row.CreatedBy!.Id, Is.EqualTo(world.Admin), "test_case.created_by, the column a delete check compares");
            Assert.That(row.Owner!.Id, Is.EqualTo(world.Lead), "and the owner is somebody else, or this test proves nothing");
        });
    }

    [Test]
    public async Task Authorship_Should_NameTheAuthorThroughTheActiveCompanysMembership_When_TheyHaveOne()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        var author = page.Items.Single(item => item.Key == "TC-3").CreatedBy;
        Assert.Multiple(() =>
        {
            Assert.That(author!.DisplayName, Is.EqualTo("L. Lead (Acme)"));
            Assert.That(author.Id, Is.EqualTo(world.Lead));
        });
    }

    [Test]
    public async Task Authorship_Should_BeListedWithANullCreatedBy_When_TheCaseHasNoAuthor()
    {
        var response = await Api.Cases(lead).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(
            new ServedJson(response.Content!).NullNamesOfItemKeyedIn("items", "TC-4"),
            Does.Contain("createdBy"),
            "created_by is nullable and a row written before authorship was recorded has none: present and null, not hidden");
    }

    [Test]
    public async Task Authorship_Should_ReadOwnerAndAuthorSeparately_When_OneIsNullAndTheOtherIsNot()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        var ownedUnauthored = page.Items.Single(item => item.Key == "TC-4");
        var authoredUnowned = page.Items.Single(item => item.Key == "TC-3");
        Assert.Multiple(() =>
        {
            Assert.That(ownedUnauthored.Owner, Is.Not.Null);
            Assert.That(ownedUnauthored.CreatedBy, Is.Null);
            Assert.That(authoredUnowned.Owner, Is.Null);
            Assert.That(authoredUnowned.CreatedBy, Is.Not.Null, "together the two rows refuse both directions of the swap");
        });
    }

    [Test]
    public async Task Classification_Should_NameFeaturesAndAllowSeveral_When_ACaseCarriesMore()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items.Single(item => item.Key == "TC-1").Features, Is.EqualTo(new[] { "Payments", "Refunds" }));
    }

    [Test]
    public async Task Classification_Should_ServeTestTypeAndLevelAsScalarsAndNullWhenUnclassified_When_TheyAreRead()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        var classified = page.Items.Single(item => item.Key == "TC-1");
        var unclassified = page.Items.Single(item => item.Key == "TC-2");
        Assert.Multiple(() =>
        {
            Assert.That(classified.TestType, Is.EqualTo("Functional"));
            Assert.That(classified.TestLevel, Is.EqualTo("API"));
            Assert.That(unclassified.TestType, Is.Null, "a case need not be classified, and nothing forces it to be");
        });
    }

    [Test]
    public async Task Classification_Should_NotRenderARetiredValueAsCurrent_When_ItIsTheOnlyOneACaseHas()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items.Single(item => item.Key == "TC-5").Features, Is.Empty, "a withdrawn classification presented as current");
    }

    [Test]
    public async Task Classification_Should_SortTagsAndServeAnEmptyArrayNotNull_When_TheCaseHasNone()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Items.Single(item => item.Key == "TC-1").Tags, Is.EqualTo(new[] { "regression", "smoke" }), "sorted, so a row's chips do not reshuffle between requests");
            Assert.That(page.Items.Single(item => item.Key == "TC-2").Tags, Is.Empty.And.Not.Null);
        });
    }
}
