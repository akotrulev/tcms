using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>GET /projects/{projectId}/cases</c> — the case list, filtered, sorted, paged and faceted behind the shared gate. Ported from
/// <c>backend/src/test/java/com/tcms/repository/CaseListEndpointTest.java</c>, one .NET group of tests per Java nested class
/// (<c>Page_</c>, <c>ByIds_</c>, <c>Ordering_</c>, <c>Filters_</c>, <c>Facets_</c>, <c>Owners_</c>, <c>Authorship_</c>,
/// <c>Classification_</c>, <c>Gates_</c>), a partial class with one file for each family.
/// </summary>
/// <remarks>
/// <para>
/// The failures the Java class exists to catch, none of which throw: ordering by the text key (<c>TC-10</c> before <c>TC-2</c>),
/// ordering an enum alphabetically, a filter silently dropped (the whole project served under a heading claiming it is narrowed),
/// a total that disagrees with the page, and an endpoint gated on the company only — every cross-company test still passes while a
/// member granted nothing receives every title in the client's repository.
/// </para>
/// <para>
/// The fixture is hostile on purpose (<see cref="CaseListSeeder"/>): two companies whose cases carry the same display keys, a
/// sibling project to leak in from, a soft-deleted case, a live case in a soft-deleted suite, an unfiled, an unowned and an
/// orphan-owned case, a literal <c>%</c> in a title, and keys 1–6, 8 and 10. Expected orders and counts are the Java test's
/// literals, never computed. Not in the Java class and added here: a literal <c>_</c> in a search term (the Java escapes it with
/// the <c>%</c>; its test exercised only the <c>%</c>).
/// </para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed partial class CaseListEndpointTests : BothBackendsTest
{
    private CaseListWorld world = null!;
    private string lead = string.Empty;
    private string noGrant = string.Empty;
    private string admin = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTheTwoCompanies()
    {
        world = await new CaseListSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        noGrant = await IssuedSessionAsync(world.NoGrant, world.Acme);
        admin = await IssuedSessionAsync(world.Admin, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
    }

    [Test]
    public async Task Page_Should_ListLiveCasesInLiveSuitesAndOnlyThose_When_TheProjectIsRead()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.Key),
            Is.EquivalentTo(new[] { "TC-1", "TC-2", "TC-3", "TC-4", "TC-5", "TC-8", "TC-10" }),
            "TC-8 is filed in no suite and is still a live case: a `suite_id IN (…)` predicate is never true of NULL, so a grid without an arm for it drops every unfiled case with no error");
    }

    [Test]
    public async Task Page_Should_LeaveASoftDeletedCaseOut_When_TheProjectIsRead()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items.Select(item => item.Key), Does.Not.Contain("TC-6"), "gone from the list, not marked in it");
    }

    [Test]
    public async Task Page_Should_LeaveALiveCaseInASoftDeletedSuiteOut_When_TheProjectIsRead()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(item => item.Key),
            Does.Not.Contain("TC-7"),
            "TC-7 is not deleted, its suite is: without the live-tree bound it keeps appearing under a folder the tree no longer shows");
    }

    [Test]
    public async Task Page_Should_CarryTwoNulls_When_ACaseIsFiledInNoSuite()
    {
        var response = await Api.Cases(lead).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var unfiled = ApiClient.Deserialize<Harness.Dtos.CasePageDto>(response).Items.Single(item => item.Key == "TC-8");
        Assert.Multiple(() =>
        {
            Assert.That(unfiled.SuiteId, Is.Null);
            Assert.That(unfiled.SuiteName, Is.Null, "the contract marks the pair nullable together, never a null id beside an empty name");
            Assert.That(
                new ServedJson(response.Content!).NullNamesOfItemKeyedIn("items", "TC-8"),
                Is.SupersetOf(new[] { "suiteId", "suiteName" }),
                "present and null on the wire, not absent");
        });
    }

    [Test]
    public async Task Page_Should_ServeEveryRequiredField_When_ACaseIsRead()
    {
        var response = await Api.Cases(lead).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var row = ApiClient.Deserialize<Harness.Dtos.CasePageDto>(response).Items.Single(item => item.Key == "TC-1");
        Assert.Multiple(() =>
        {
            Assert.That(
                new ServedJson(response.Content!).NamesOfItemKeyedIn("items", "TC-1"),
                Is.SupersetOf(new[]
                {
                    "id", "key", "keySeq", "title", "suiteId", "suiteName", "priority", "lifecycleStatus", "automationStatus", "stepFormat", "owner",
                    "createdBy", "features", "tags", "healthSignals", "updatedAt",
                }),
                "TestCaseSummary's required fields per openapi.yaml");
            Assert.That(row.SuiteName, Is.EqualTo("Refunds"), "resolved server-side, so the grid does not need the tree loaded");
            Assert.That(row.KeySeq, Is.EqualTo(1));
            Assert.That(row.StepFormat, Is.EqualTo(Tcms.Http.Contract.StepFormat.STRUCTURED));
            Assert.That(row.LifecycleStatus, Is.EqualTo(Tcms.Http.Contract.LifecycleStatus.APPROVED));
        });
    }

    [Test]
    public async Task Page_Should_ServeAnEmptyHealthSignalArray_When_NoRecomputeHasRun()
    {
        var response = await Api.Cases(lead).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var page = ApiClient.Deserialize<Harness.Dtos.CasePageDto>(response);
        Assert.Multiple(() =>
        {
            Assert.That(page.Items, Is.Not.Empty);
            Assert.That(page.Items.Select(item => item.HealthSignals), Has.All.Not.Null, "never null: the contract marks it required");
            Assert.That(page.Items.SelectMany(item => item.HealthSignals), Is.Empty, "this fixture never runs the recompute, so case_health has no rows");
        });
    }

    [Test]
    public async Task Page_Should_ServeLastResultAsAnExplicitNull_When_TheCaseHasNeverRun()
    {
        var response = await Api.Cases(lead).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(
            new ServedJson(response.Content!).NullNamesOfItemKeyedIn("items", "TC-1"),
            Does.Contain("lastResult"),
            "present lets a client tell 'never run' from 'this server does not serve last results'; null stops a fabricated UNTESTED result");
    }

    [Test]
    public async Task Page_Should_NeverExposeCompanyOrProjectIds_When_ACaseIsServed()
    {
        var response = await Api.Cases(lead).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(new ServedJson(response.Content!).ItemNamesIn("items"), Does.Not.Contain("companyId").And.Not.Contain("projectId"));
    }

    [Test]
    public async Task Page_Should_AgreeWithThePickersCaseCount_When_TheProjectHoldsALiveCaseInADeletedSuite()
    {
        var projects = await Api.Projects(lead).ListAsync(Cancellation);
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                projects.Single(project => project.Id == world.Banking).CaseCount,
                Is.EqualTo(page.Total),
                "the picker and this list are two queries on two screens: it must not count TC-7 (live in a deleted folder) and must count TC-8 (filed nowhere)");
            Assert.That(page.Total, Is.EqualTo(7));
        });
    }

    [Test]
    public async Task Page_Should_AnswerAnEmptyPageAndOk_When_TheProjectHasNoSuites()
    {
        var page = await Api.Cases(admin).ListAsync(world.Empty, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Items, Is.Empty, "the state of every freshly provisioned project: not the gate's 404");
            Assert.That(page.Total, Is.Zero);
            Assert.That(page.Facets, Has.Count.EqualTo(4), "an absent array would be a different response shape for the case a consumer is least likely to have exercised");
        });
    }

    [Test]
    public async Task ByIds_Should_NameCasesDirectlyInTheEndpointsOwnOrder_When_IdsArrivedTheOtherWay()
    {
        var page = await Api.Cases(lead).ListAsync(
            world.Banking,
            CaseQuery.Of(("id", world.Cases["tc10"].ToString()), ("id", world.Cases["tc2"].ToString())),
            HttpStatusCode.OK,
            Cancellation);

        Assert.That(page.Items.Select(item => item.Key), Is.EqualTo(new[] { "TC-2", "TC-10" }), "the order is the endpoint's (key_seq), not the caller's");
    }

    [Test]
    public async Task ByIds_Should_NarrowTheOtherFilters_When_ASuiteIsNamedToo()
    {
        var page = await Api.Cases(lead).ListAsync(
            world.Banking,
            CaseQuery.Of(("id", world.Cases["tc1"].ToString()), ("id", world.Cases["tc5"].ToString()), ("suiteId", world.Checkout.ToString())),
            HttpStatusCode.OK,
            Cancellation);

        Assert.That(page.Items.Select(item => item.Key), Is.EqualTo(new[] { "TC-5" }), "a filter, not a mode: not all three and not the suite's whole membership");
    }

    [Test]
    public async Task ByIds_Should_MatchNothingAndAnswerOk_When_TheIdIsAnotherProjectsCase()
    {
        var page = await Api.Cases(lead).ListAsync(
            world.Banking, CaseQuery.Of(("id", world.Cases["umb1"].ToString())), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items, Is.Empty, "'none of them are here' is the answer, not a 404 or a 400 about an id the caller may legitimately hold from elsewhere");
    }

    [Test]
    public async Task ByIds_Should_CollapseARepeatedId_When_ItIsNamedTwice()
    {
        var page = await Api.Cases(lead).ListAsync(
            world.Banking,
            CaseQuery.Of(("id", world.Cases["tc1"].ToString()), ("id", world.Cases["tc1"].ToString())),
            HttpStatusCode.OK,
            Cancellation);

        Assert.That(page.Items.Select(item => item.Key), Is.EqualTo(new[] { "TC-1" }));
    }

    [Test]
    public async Task ByIds_Should_BeNoFilter_When_NoIdIsGiven()
    {
        var page = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items, Is.Not.Empty, "an `id IN ()` built for the absent case would answer nothing to every request in the product");
    }

    [Test]
    public async Task Gates_Should_LeaveASiblingProjectsCasesOut_When_TheKeysCollide()
    {
        var banking = await Api.Cases(admin).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);
        var mobile = await Api.Cases(admin).ListAsync(world.Mobile, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(mobile.Items, Is.Not.Empty, "the sibling really is populated, or the assertion below is vacuous");
            Assert.That(banking.Items.Select(item => item.Id).Intersect(mobile.Items.Select(item => item.Id)), Is.Empty);
        });
    }

    [Test]
    public async Task Gates_Should_ListTheOtherClientsIdenticallyKeyedCasesAsDifferentRows_When_BothAreRead()
    {
        var umbra = await Api.Cases(outsider).ListAsync(world.UmbraBanking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);
        var acme = await Api.Cases(lead).ListAsync(world.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(umbra.Items.Select(item => item.Key), Does.Contain("TC-1"), "display keys are company-scoped, so TC-1 exists on both sides: the fixture is only hostile if it collides");
            Assert.That(acme.Items.Select(item => item.Id).Intersect(umbra.Items.Select(item => item.Id)), Is.Empty);
        });
    }

    [Test]
    public async Task Gates_Should_AnswerNotFound_When_AMemberHoldsNoGrantOnTheProject()
    {
        var response = await Api.Cases(noGrant).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);

        Assert.That(
            response.StatusCode,
            Is.EqualTo(HttpStatusCode.NotFound),
            "the forbidden rows are in the caller's own company: only the grant gate stands between a member granted nothing and every title in the client's repository");
    }

    [Test]
    public async Task Gates_Should_ServeTheProject_When_TheCallerHoldsAGrantOnIt()
    {
        var response = await Api.Cases(lead).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the refusal above is the gate, not a broken route");
    }

    [Test]
    public async Task Gates_Should_AnswerUngrantedForeignAndAbsentProjectsIdentically_When_EachIsAsked()
    {
        var ungranted = await Api.Cases(lead).ListRawAsync(world.Mobile, CaseQuery.Empty, Cancellation);
        var foreign = await Api.Cases(lead).ListRawAsync(world.UmbraBanking, CaseQuery.Empty, Cancellation);
        var absent = await Api.Cases(lead).ListRawAsync(Ids.NewId(), CaseQuery.Empty, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { ungranted.StatusCode, foreign.StatusCode, absent.StatusCode },
                Is.EqualTo(new[] { HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound }),
                "told apart, the response becomes a probe for what exists in another client's tenancy");
            Assert.That(ApiClient.Body(foreign), Is.Empty, "a 404 that explains itself is still an oracle");
            Assert.That(ApiClient.Body(absent), Is.Empty);
        });
    }

    [Test]
    public async Task Gates_Should_ReachEveryProjectOfTheCompanyAndNoOther_When_TheGrantIsCompanyScope()
    {
        var banking = await Api.Cases(admin).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);
        var mobile = await Api.Cases(admin).ListRawAsync(world.Mobile, CaseQuery.Empty, Cancellation);
        var foreign = await Api.Cases(admin).ListRawAsync(world.UmbraBanking, CaseQuery.Empty, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(banking.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(mobile.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "every project of the company the grant covers, and that company is the whole point");
        });
    }

    [Test]
    public async Task Gates_Should_AnswerUnauthorized_When_TheCallerIsAnonymous()
    {
        var response = await Api.Cases(string.Empty).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
