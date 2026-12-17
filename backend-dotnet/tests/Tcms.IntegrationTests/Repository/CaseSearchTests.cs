using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>GET /cases/search</c> — the one case read that spans projects. Ported from
/// <c>backend/src/test/java/com/tcms/repository/CaseSearchTest.java</c>.
/// </summary>
/// <remarks>
/// <para>
/// Row-level security does not help here: the policy predicate is the company, and every project in the fixture's Acme is in the
/// caller's company, so the database serves all seven matching rows to the caller's own session and the narrowing to the two
/// they were granted is entirely the application's. A test about the page passes straight through the defect, because filtering
/// after an unrestricted read leaves a page that is exactly right: what is wrong is the total, a name-free existence claim about
/// projects the caller cannot see, and the paging, which is computed over rows they cannot reach. So the first assertion is on
/// the count and the second on a page too small to witness the difference.
/// </para>
/// <para>
/// The fixture arranges every wrong answer as a different number: 2 is right, 7 the company-wide leak, 8 counts the soft-deleted
/// row, 3 a per-project loop that forgot a grant. <c>TC-1</c> sorts first of all seven and is in a project the caller was not
/// granted, so a post-filter at <c>size=1</c> returns an empty page beside a total of 7. Every filed case is filed, because the
/// cross-project read applies no live-tree bound and must not be confused with "unfiled only"; <c>TC-8</c> is unfiled so both
/// halves are covered.
/// </para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class CaseSearchTests : BothBackendsTest
{
    private CaseSearchWorld world = null!;
    private string seeker = string.Empty;
    private string noGrant = string.Empty;
    private string admin = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTheProjects()
    {
        world = await new CaseSearchSeeder(Seed).SeedAsync(Cancellation);
        seeker = await IssuedSessionAsync(world.Seeker, world.Acme);
        noGrant = await IssuedSessionAsync(world.NoGrant, world.Acme);
        admin = await IssuedSessionAsync(world.Admin, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
    }

    [Test]
    public async Task Count_Should_CountOnlyTheGrantedProjects_When_TheCompanyHoldsMoreMatchingCases()
    {
        var page = await Api.CaseSearch(seeker).SearchAsync(CaseQuery.Of(("q", "refund"), ("size", "200")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Total, Is.EqualTo(2), "7 means the count ran before the narrowing; 8 additionally counted the soft-deleted row");
            Assert.That(page.Items.Select(hit => hit.Key), Is.EqualTo(new[] { "TC-2", "TC-5" }), "the page agrees with the count beside it");
        });
    }

    [Test]
    public async Task Count_Should_ReportTheNarrowedTotal_When_TheOnePageCannotWitnessTheFilter()
    {
        var page = await Api.CaseSearch(seeker).SearchAsync(
            CaseQuery.Of(("q", "refund"), ("size", "1"), ("sort", "keySeq,asc")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Total, Is.EqualTo(2), "the same claim as the test above, made where the page carries no evidence either way");
            Assert.That(
                page.Items.Select(hit => hit.Key),
                Is.EqualTo(new[] { "TC-2" }),
                "TC-1 sorts first of all seven and is in an ungranted project: narrowed after the read, page 0 would be empty");
        });
    }

    [Test]
    public async Task Count_Should_BeTheApplicationsNarrowing_When_TheUngrantedRowsAreInTheCallersOwnCompany()
    {
        var inTheCompany = await CaseRows.LiveTitleMatchesAsync(world.Acme, "refund", Cancellation);
        var page = await Api.CaseSearch(seeker).SearchAsync(CaseQuery.Of(("q", "refund"), ("size", "200")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(inTheCompany, Is.EqualTo(7), "seven matching rows in one company, five in projects the caller holds no grant on: RLS refuses none");
            Assert.That(page.Total, Is.EqualTo(2), "and the application, not the database, is what reduces seven to two");
        });
    }

    [Test]
    public async Task Personas_Should_SeeNothingAndNotBeRefused_When_AMemberHoldsNoGrants()
    {
        var page = await Api.CaseSearch(noGrant).SearchAsync(CaseQuery.Of(("q", "refund")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Total, Is.Zero, "a 403 would make 'you hold no grants' distinguishable from 'nothing matched'");
            Assert.That(page.Items, Is.Empty);
        });
    }

    [Test]
    public async Task Personas_Should_SeeEveryProject_When_ACompanyAdminHoldsNoPerProjectGrant()
    {
        var page = await Api.CaseSearch(admin).SearchAsync(
            CaseQuery.Of(("q", "refund"), ("size", "200"), ("sort", "keySeq,asc")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Total, Is.EqualTo(7), "the narrowing is a grant question, and a company-scope grant reaches projects with no row");
            Assert.That(page.Items.Select(hit => hit.Key), Is.EqualTo(new[] { "TC-1", "TC-2", "TC-3", "TC-4", "TC-5", "TC-6", "TC-7" }));
        });
    }

    [Test]
    public async Task Personas_Should_SeeOnlyTheirOwnCompany_When_AnotherClientHoldsTheSameTitleAndKey()
    {
        var page = await Api.CaseSearch(outsider).SearchAsync(CaseQuery.Of(("q", "refund"), ("size", "200")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Total, Is.EqualTo(1), "Umbra's TC-1 has Acme's title and key: scoping on either would answer 2");
            Assert.That(page.Items.Single().ProjectId, Is.EqualTo(world.UmbraOne));
        });
    }

    [Test]
    public async Task ProjectFilter_Should_MatchNothing_When_TheProjectIsUngranted()
    {
        var page = await Api.CaseSearch(seeker).SearchAsync(
            CaseQuery.Of(("q", "refund"), ("projectId", world.Ungranted.ToString())), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Total, Is.Zero, "no 400 and no 404: an ungranted project and a missing one are indistinguishable");
    }

    [Test]
    public async Task ProjectFilter_Should_IntersectTheVisibleSet_When_TheProjectIsGranted()
    {
        var page = await Api.CaseSearch(admin).SearchAsync(
            CaseQuery.Of(("q", "refund"), ("projectId", world.Granted.ToString())), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Total, Is.EqualTo(2), "the parameter narrows within what the caller can already see");
    }

    [Test]
    public async Task ProjectFilter_Should_MatchNothing_When_TheProjectDoesNotExist()
    {
        var page = await Api.CaseSearch(admin).SearchAsync(
            CaseQuery.Of(("q", "refund"), ("projectId", Ids.NewId().ToString())), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Total, Is.Zero, "the same answer as an ungranted one");
    }

    [Test]
    public async Task KeyLookup_Should_FindTheCaseInWhicheverProjectHoldsIt_When_TheCallerCanSeeThatProject()
    {
        var page = await Api.CaseSearch(admin).SearchAsync(CaseQuery.Of(("q", "TC-4")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Total, Is.EqualTo(1));
            Assert.That(page.Items.Select(hit => hit.Key), Is.EqualTo(new[] { "TC-4" }));
            Assert.That(
                page.Items.Single().ProjectId,
                Is.EqualTo(world.Ungranted),
                "keys come from a company counter, so TC-4 names one case in the company and the caller does not know which project holds it");
        });
    }

    [Test]
    public async Task KeyLookup_Should_MatchNothing_When_TheKeyIsInAProjectTheCallerWasNotGranted()
    {
        var page = await Api.CaseSearch(seeker).SearchAsync(CaseQuery.Of(("q", "TC-4")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Total, Is.Zero, "a key lookup looks like an id lookup, not a search, and is the gate somebody forgets: no 404, no hint the key exists");
    }

    [Test]
    public async Task Scope_Should_LeaveASoftDeletedCaseOutAndUncounted_When_ItsTitleMatches()
    {
        var page = await Api.CaseSearch(seeker).SearchAsync(CaseQuery.Of(("q", "refund"), ("size", "200")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Items.Select(hit => hit.Title), Does.Not.Contain("Refund (deleted)"));
            Assert.That(page.Total, Is.EqualTo(2), "8 would mean deletedAt IS NULL was lost");
        });
    }

    [Test]
    public async Task Scope_Should_FindAnUnfiledCase_When_TheSearchAppliesNoSuiteBound()
    {
        var unfiled = await Api.CaseSearch(admin).SearchAsync(CaseQuery.Of(("q", "unfiled"), ("size", "200")), HttpStatusCode.OK, Cancellation);
        var filed = await Api.CaseSearch(admin).SearchAsync(CaseQuery.Of(("q", "refund"), ("size", "200")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(unfiled.Items.Select(hit => hit.Key), Is.EqualTo(new[] { "TC-8" }));
            Assert.That(
                filed.Items,
                Has.Count.EqualTo(7),
                "the filed rows are still there: a scope read as `suite_id IS NULL` would answer TC-8 alone and drop the seven");
        });
    }

    [Test]
    public async Task Scope_Should_FindACaseInASoftDeletedSuite_When_ItIsSearchedFor()
    {
        var page = await Api.CaseSearch(seeker).SearchAsync(CaseQuery.Of(("q", "rebate"), ("size", "200")), HttpStatusCode.OK, Cancellation);

        Assert.That(
            page.Items.Select(hit => hit.Key),
            Is.EqualTo(new[] { "TC-9" }),
            "absent from that project's own grid, present here: a case hidden behind a deleted folder is the one somebody cannot find");
    }

    [Test]
    public async Task Hit_Should_NameItsProject_When_ItIsServed()
    {
        var page = await Api.CaseSearch(admin).SearchAsync(CaseQuery.Of(("q", "refund"), ("size", "200")), HttpStatusCode.OK, Cancellation);

        var inGranted = page.Items.Single(hit => hit.Key == "TC-2");
        Assert.Multiple(() =>
        {
            Assert.That(page.Items.Select(hit => hit.ProjectKey), Has.All.Not.Null.And.Not.Empty);
            Assert.That(page.Items.Select(hit => hit.ProjectName), Has.All.Not.Null.And.Not.Empty);
            Assert.That(page.Items.Select(hit => hit.ProjectId), Has.All.Not.EqualTo(Guid.Empty));
            Assert.That(inGranted.ProjectKey, Is.EqualTo("CSGRA"));
            Assert.That(inGranted.ProjectName, Is.EqualTo("Granted Product"), "from the gated project, not from a second lookup");
        });
    }

    [Test]
    public async Task Hit_Should_ServeEveryRequiredFieldAndNothingTenantOrSuite_When_ItIsServed()
    {
        var response = await Api.CaseSearch(admin).SearchRawAsync(CaseQuery.Of(("q", "refund"), ("size", "200")), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var served = new ServedJson(response.Content!).NamesOfItemKeyedIn("items", "TC-2");
        Assert.Multiple(() =>
        {
            Assert.That(
                served,
                Is.SupersetOf(new[]
                {
                    "id", "key", "keySeq", "title", "projectId", "projectKey", "projectName", "lifecycleStatus", "automationStatus", "priority",
                    "updatedAt",
                }),
                "CaseSearchHit's required fields per openapi.yaml");
            Assert.That(served, Does.Not.Contain("companyId"), "the company never goes on the wire");
            Assert.That(served, Does.Not.Contain("suiteId"), "a suite is one project's folder");
        });
    }

    [Test]
    public async Task Paging_Should_RepeatNothingAndMissNothing_When_TheHitsSpanProjects()
    {
        var first = await Api.CaseSearch(admin).SearchAsync(CaseQuery.Of(("q", "refund"), ("size", "3"), ("page", "0")), HttpStatusCode.OK, Cancellation);
        var second = await Api.CaseSearch(admin).SearchAsync(CaseQuery.Of(("q", "refund"), ("size", "3"), ("page", "1")), HttpStatusCode.OK, Cancellation);
        var third = await Api.CaseSearch(admin).SearchAsync(CaseQuery.Of(("q", "refund"), ("size", "3"), ("page", "2")), HttpStatusCode.OK, Cancellation);

        var seen = first.Items.Concat(second.Items).Concat(third.Items).Select(hit => hit.Key).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(seen, Is.Unique, "the key sequence is a company counter and so a total order across projects; the schema does not enforce it, so this does");
            Assert.That(seen, Is.EquivalentTo(new[] { "TC-1", "TC-2", "TC-3", "TC-4", "TC-5", "TC-6", "TC-7" }));
        });
    }

    [Test]
    public async Task Refusals_Should_NameTheThreeBounds_When_NoQueryOwnerOrTagIsGiven()
    {
        var response = await Api.CaseSearch(seeker).SearchRawAsync(CaseQuery.Of(("size", "200")), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "400 and not 404: nothing failed to resolve");
        Assert.That(ApiClient.Body(response), Does.Contain("q").And.Contain("ownerId").And.Contain("tag"));
    }

    [Test]
    public async Task Refusals_Should_RefuseRatherThanClamp_When_TheQueryIsOneCharacter()
    {
        var response = await Api.CaseSearch(seeker).SearchRawAsync(CaseQuery.Of(("q", "r")), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "LIKE '%r%' over a whole company is the unbounded read wearing a filter");
    }

    [Test]
    public async Task Refusals_Should_NotTreatAnEnumFilterAsABound_When_NothingElseIsGiven()
    {
        var response = await Api.CaseSearch(seeker).SearchRawAsync(
            CaseQuery.Of(("lifecycleStatus", "APPROVED"), ("size", "200")), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "'every APPROVED case in every project I can see' is still company-sized");
    }

    [Test]
    public async Task OwnerFilter_Should_SpanProjects_When_TheCallerCanSeeThemAll()
    {
        var page = await Api.CaseSearch(admin).SearchAsync(
            CaseQuery.Of(("ownerId", world.Seeker.ToString()), ("size", "200")), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Total, Is.EqualTo(2));
            Assert.That(page.Items.Select(hit => hit.ProjectId), Is.EquivalentTo(new[] { world.Granted, world.Ungranted }), "one case in each");
        });
    }

    [Test]
    public async Task OwnerFilter_Should_BeNarrowedByTheGrant_When_TheOwnerHoldsCasesInAnUngrantedProject()
    {
        var page = await Api.CaseSearch(seeker).SearchAsync(
            CaseQuery.Of(("ownerId", world.Seeker.ToString()), ("size", "200")), HttpStatusCode.OK, Cancellation);

        Assert.That(page.Total, Is.EqualTo(1), "the seeker owns one case in each project and only the first is theirs to see: 2 would be the leak");
    }

    [Test]
    public async Task Gates_Should_AnswerUnauthorized_When_TheCallerIsAnonymous()
    {
        var response = await Api.CaseSearch(string.Empty).SearchRawAsync(CaseQuery.Of(("q", "refund")), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
