using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>GET /projects/{projectId}/conditions</c> — the library behind the shared project gate. Ported from
/// <c>backend/src/test/java/com/tcms/repository/ConditionLibraryEndpointTest.java</c>, one .NET group of tests per Java nested class: <c>Library_</c>, <c>Type_</c>
/// (the Java <c>TypeFilter</c>), <c>Search_</c> and <c>Gate_</c>.
/// </summary>
/// <remarks>
/// The fixture is deliberately hostile (see <see cref="ConditionLibraryWorld"/>): two companies whose libraries carry identical titles, so only ids prove the scoping; a sibling
/// project in the same company; one entry of each type; a retired one; and a pair of titles for each <c>LIKE</c> metacharacter that only an escaped search tells apart. The stored
/// <c>usage_count</c>s rank the two "log" entries the opposite way to the real attachments, so a regression that serves the column reverses the list. Each test seeds its own two
/// companies, where the Java seeded its rows once and let every test read them.
/// Not ported: the Java's one repository-level test (<c>Predicate</c>), which called <c>ConditionRepository.findLibrary</c> directly: the sibling-project test below asserts the
/// same project bound through the endpoint, and a .NET repository's own seam is the unit test B6 writes. Not in the Java class: the 401 stays one (the Java had it too).
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ConditionLibraryEndpointTests : BothBackendsTest
{
    private ConditionLibraryWorld world = null!;
    private string lead = string.Empty;
    private string noGrant = string.Empty;
    private string admin = string.Empty;
    private string outsider = string.Empty;

    private CaseLifecycleWorld Crew => world.Crew;

    [SetUp]
    public async Task SeedTheLibraries()
    {
        world = await new ConditionLibrarySeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(Crew.Lead, Crew.Acme);
        noGrant = await IssuedSessionAsync(Crew.NoGrant, Crew.Acme);
        admin = await IssuedSessionAsync(Crew.Admin, Crew.Acme);
        outsider = await IssuedSessionAsync(Crew.Outsider, Crew.Umbra);
    }

    [Test]
    public async Task Library_Should_ReturnEveryLiveEntryAndOnlyThose_When_TheLeadListsBanking()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            library.Select(entry => entry.Title),
            Is.EquivalentTo(
                new[]
                {
                    "Log in as standard user",
                    "Navigate to Billing",
                    "Log out",
                    "Reset test payment data",
                    "A 100% refund is available",
                    "Seed a user_account row",
                    "Refund 1000 EUR in full",
                    "Seed a user account row",
                }));
    }

    [Test]
    public async Task Library_Should_LeaveARetiredEntryOutOfTheResponse_When_ItIsRetired()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(library, Is.Not.Empty, "an empty library would pass the next line vacuously");
            Assert.That(library.Select(entry => entry.Id), Does.Not.Contain(world.Retired), "retired is gone from the response, not marked in it: serving it offers a withdrawn precondition for a new case");
        });
    }

    [Test]
    public async Task Library_Should_RankByTheRealAttachmentsAndNotTheStoredColumn_When_TwoEntriesMatch()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("q", "log"));

        Assert.That(
            library.Select(entry => entry.Title),
            Is.EqualTo(new[] { "Log in as standard user", "Log out" }),
            "stored: Log out 412 then Log in 203; attached: Log in by two cases then Log out by one, the opposite order");
    }

    [Test]
    public async Task Library_Should_ServeEveryFieldTheContractRequires_When_AnEntryIsListed()
    {
        var response = await Api.Conditions(lead).ListRawAsync(Crew.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var library = ApiClient.Deserialize<List<Tcms.Http.Contract.Condition>>(response);
        var entry = library.Single(condition => condition.Title == "Log in as standard user");
        Assert.Multiple(() =>
        {
            Assert.That(new ServedJson(ApiClient.Body(response)).ItemNames(), Is.SupersetOf(new[] { "id", "title", "type", "body", "usageCount", "suiteUsageCount", "lockVersion" }));
            Assert.That(entry.Id, Is.EqualTo(world.LogIn));
            Assert.That(entry.Type.ToString(), Is.EqualTo("PRE"));
        });
    }

    [Test]
    public async Task Library_Should_CountDistinctLiveCasesAndNotRowsOrTheColumn_When_AnEntryIsAttachedFourTimes()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            library.Single(entry => entry.Id == world.LogIn).UsageCount,
            Is.EqualTo(2),
            "203 serves the stored column, 4 skips DISTINCT and the deleted filter, 3 is COUNT(*) or counts the retired case, 2 is right");
    }

    [Test]
    public async Task Library_Should_CountASuiteAttachmentSeparately_When_NoCaseAttachesTheEntry()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation);

        var navigate = library.Single(entry => entry.Id == world.Navigate);
        Assert.Multiple(() =>
        {
            Assert.That(navigate.UsageCount, Is.Zero, "no case attaches this entry");
            Assert.That(navigate.SuiteUsageCount, Is.EqualTo(1), "one suite does, and every case beneath it inherits");
        });
    }

    [Test]
    public async Task Library_Should_ReportZeroOnBothCounts_When_NothingAttachesTheEntry()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation);

        var reset = library.Single(entry => entry.Id == world.Reset);
        Assert.Multiple(() =>
        {
            Assert.That(reset.UsageCount, Is.Zero);
            Assert.That(reset.SuiteUsageCount, Is.Zero);
        });
    }

    [Test]
    public async Task Library_Should_ServeTheBodyAsTheOrderedListOfActions_When_AnEntryHasTwo()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            library.Single(entry => entry.Id == world.LogIn).Body,
            Is.EqualTo(new[] { "Open the application", "Enter valid credentials" }),
            "the order is the content");
    }

    [Test]
    public async Task Library_Should_ServeAnEmptyBodyAsAnEmptyArrayAndNeverNull_When_AnEntryHasNoActions()
    {
        var response = await Api.Conditions(lead).ListRawAsync(Crew.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var library = ApiClient.Deserialize<List<Tcms.Http.Contract.Condition>>(response);
        Assert.Multiple(() =>
        {
            Assert.That(library.Single(entry => entry.Id == world.LogOut).Body, Is.Empty);
            Assert.That(new ServedJson(ApiClient.Body(response)).NullItemNames(), Does.Not.Contain("body"), "the contract marks body required, so the SPA cannot null-check it");
        });
    }

    [Test]
    public async Task Library_Should_Answer200WithAnEmptyList_When_TheProjectHasNoConditions()
    {
        var response = await Api.Conditions(admin).ListRawAsync(world.Empty, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "every freshly provisioned project is in this state, so it is not a missing project");
        Assert.That(ApiClient.Deserialize<List<Tcms.Http.Contract.Condition>>(response), Is.Empty);
    }

    [Test]
    public async Task Library_Should_NeverExposeTheCompanyOrProjectColumns_When_EntriesAreListed()
    {
        var response = await Api.Conditions(lead).ListRawAsync(Crew.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var names = new ServedJson(ApiClient.Body(response)).ItemNames();
        Assert.Multiple(() =>
        {
            Assert.That(names, Is.Not.Empty);
            Assert.That(names, Does.Not.Contain("companyId"), "the field a client has no business seeing");
            Assert.That(names, Does.Not.Contain("projectId"), "the one a future author would try to send to pick a scope");
        });
    }

    [Test]
    public async Task Type_Should_IncludeBoth_When_PreIsAsked()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("type", "PRE"));

        Assert.That(
            library.Select(entry => entry.Title),
            Is.EquivalentTo(
                new[]
                {
                    "Log in as standard user",
                    "Navigate to Billing",
                    "A 100% refund is available",
                    "Seed a user_account row",
                    "Refund 1000 EUR in full",
                    "Seed a user account row",
                    "Reset test payment data",
                }),
            "exact matching would answer 200 with a plausible list and withhold the entry declared reusable either way");
    }

    [Test]
    public async Task Type_Should_IncludeBothAndExcludeEveryPre_When_PostIsAsked()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("type", "POST"));

        Assert.That(library.Select(entry => entry.Title), Is.EquivalentTo(new[] { "Log out", "Reset test payment data" }));
    }

    [Test]
    public async Task Type_Should_ServeTheBothEntryOnceInEachListAndReportWhatItIs_When_PreAndPostAreAsked()
    {
        var pre = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("type", "PRE"));
        var post = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("type", "POST"));

        Assert.Multiple(() =>
        {
            Assert.That(pre.Count(entry => entry.Id == world.Reset), Is.EqualTo(1), "one row, not one per role");
            Assert.That(post.Count(entry => entry.Id == world.Reset), Is.EqualTo(1));
            Assert.That(pre.Single(entry => entry.Id == world.Reset).Type.ToString(), Is.EqualTo("BOTH"), "the response reports what the row is, never what the filter asked for");
        });
    }

    [Test]
    public async Task Type_Should_AskForTheEntriesDeclaredUsableEitherWayExactly_When_BothIsAsked()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("type", "BOTH"));

        Assert.That(library.Select(entry => entry.Title), Is.EqualTo(new[] { "Reset test payment data" }));
    }

    [Test]
    public async Task Type_Should_MeanNoFilter_When_ItIsOmitted()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(library, Has.Count.EqualTo(8), "an empty collection bound into IN () is a syntax error, so no opinion resolves to all three values");
    }

    [Test]
    public async Task Type_Should_Answer400_When_ItDoesNotParse()
    {
        var response = await Api.Conditions(lead).ListRawAsync(Crew.Banking, Cancellation, ("type", "NOPE"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "a dropped filter offers postconditions in a precondition picker");
    }

    [Test]
    public async Task Search_Should_MatchASubstringOfTheTitleCaseInsensitively_When_QIsUppercase()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("q", "BILLING"));

        Assert.That(library.Select(entry => entry.Title), Is.EqualTo(new[] { "Navigate to Billing" }));
    }

    [TestCase("")]
    [TestCase("  ")]
    public async Task Search_Should_BeNoFilter_When_QIsBlank(string q)
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("q", q));

        Assert.That(library, Has.Count.EqualTo(8), "?q= arrives whenever the SPA's search box is cleared");
    }

    [Test]
    public async Task Search_Should_SearchForALiteralPercent_When_QContainsOne()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("q", "100%"));

        Assert.That(
            library.Select(entry => entry.Title),
            Is.EqualTo(new[] { "A 100% refund is available" }),
            "unescaped, 100% means contains 100 and would sweep in Refund 1000 EUR in full");
    }

    [Test]
    public async Task Search_Should_SearchForALiteralUnderscore_When_QContainsOne()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("q", "user_account"));

        Assert.That(
            library.Select(entry => entry.Title),
            Is.EqualTo(new[] { "Seed a user_account row" }),
            "unescaped, _ matches one character and would sweep in the spaced spelling");
    }

    [Test]
    public async Task Search_Should_AndTheFilters_When_QAndTypeAreSent()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("q", "log"), ("type", "POST"));

        Assert.That(library.Select(entry => entry.Title), Is.EqualTo(new[] { "Log out" }));
    }

    [Test]
    public async Task Search_Should_AnswerAnEmpty200_When_NothingMatches()
    {
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("q", "zzzz"));

        Assert.That(library, Is.Empty, "a user who cannot load the dialog cannot clear the query that emptied it");
    }

    [Test]
    public async Task Search_Should_NotReachTheBody_When_TheTermIsOnlyInABody()
    {
        var control = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("q", "billing"));
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation, ("q", "account menu"));

        Assert.Multiple(() =>
        {
            Assert.That(control, Is.Not.Empty, "the query path answers, so an empty answer below is the search and not a broken route");
            Assert.That(library, Is.Empty, "a LIKE over the title: when the full-text path lands and the corpus includes the body, update this expectation, do not reinstate the narrower query");
        });
    }

    [Test]
    public async Task Gate_Should_NotServeASiblingProjectsConditions_When_TheTitlesCollide()
    {
        var mobile = await Api.Conditions(admin).ListAsync(Crew.Locked, HttpStatusCode.OK, Cancellation);
        var banking = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(mobile.Select(entry => entry.Title), Is.EqualTo(new[] { "Log in as standard user" }), "the sibling really is populated, so does-not-contain below is not vacuous");
            Assert.That(banking.Select(entry => entry.Id), Does.Not.Contain(world.MobileLogIn));
            Assert.That(banking, Is.Not.Empty);
        });
    }

    [Test]
    public async Task Gate_Should_NotServeTheOtherClientsConditions_When_TheTitlesCollide()
    {
        var umbra = await Api.Conditions(outsider).ListAsync(Crew.UmbraBanking, HttpStatusCode.OK, Cancellation);
        var banking = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(umbra.Select(entry => entry.Title), Is.EqualTo(new[] { "Log in as standard user" }), "the fixture is only hostile if the other side really collides");
            Assert.That(banking.Select(entry => entry.Id), Does.Not.Contain(world.UmbraLogIn));
        });
    }

    [Test]
    public async Task Gate_Should_Answer404NotTheLibrary_When_TheMemberHoldsNoGrant()
    {
        var response = await Api.Conditions(noGrant).ListRawAsync(Crew.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the forbidden rows are in the caller's own company, and a library describes how the client's system is operated");
    }

    [Test]
    public async Task Gate_Should_Answer200_When_TheCallerHoldsAGrantOnTheProject()
    {
        var response = await Api.Conditions(lead).ListRawAsync(Crew.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the refusal above is the gate and not a broken route");
    }

    [Test]
    public async Task Gate_Should_AnswerTheSameBodilessNotFound_When_TheProjectIsUngrantedForeignOrUnknown()
    {
        var ungranted = await Api.Conditions(lead).ListRawAsync(Crew.Locked, Cancellation);
        var foreign = await Api.Conditions(lead).ListRawAsync(Crew.UmbraBanking, Cancellation);
        var unknown = await Api.Conditions(lead).ListRawAsync(Ids.NewId(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ungranted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "told apart, the response is a probe for what exists in another client's tenancy");
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(ApiClient.Body(foreign), Is.Empty, "a 404 that explains itself is still an oracle");
            Assert.That(ApiClient.Body(unknown), Is.Empty);
        });
    }

    [Test]
    public async Task Gate_Should_BeAppliedBeforeTheFilters_When_AQueryIsAdded()
    {
        var response = await Api.Conditions(noGrant).ListRawAsync(Crew.Banking, Cancellation, ("q", "log"), ("type", "PRE"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a 404 that becomes an empty 200 once a filter is added tells the caller the project exists");
    }

    [Test]
    public async Task Gate_Should_ReachEveryProjectOfTheCompany_When_TheGrantIsCompanyScope()
    {
        var banking = await Api.Conditions(admin).ListRawAsync(Crew.Banking, Cancellation);
        var locked = await Api.Conditions(admin).ListRawAsync(Crew.Locked, Cancellation);
        var umbra = await Api.Conditions(admin).ListRawAsync(Crew.UmbraBanking, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(banking.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(locked.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(umbra.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "every project in the company the grant covers, and that company is the whole point");
        });
    }

    [Test]
    public async Task Gate_Should_Answer401_When_NoTokenIsSent()
    {
        var response = await Api.Conditions(string.Empty).ListRawAsync(Crew.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
