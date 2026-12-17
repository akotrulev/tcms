using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>GET /projects/{projectId}/cases/{caseId}/versions</c> — newest first, gapped where history is gapped, gated as a read. Ported
/// from <c>backend/src/test/java/com/tcms/repository/CaseVersionEndpointTest.java</c>, one .NET group of tests per Java nested class
/// (<c>Listing_</c>, <c>Authors_</c>, <c>Gate_</c>, <c>CrossCompany_</c>).
/// </summary>
/// <remarks>
/// What the Java class caught: the order reversed (the unique index makes an ascending read the likely plan, the reverse of the
/// contract); an empty history answered as 404 (most cases of an existing installation have none); a v1 gap filled in; an author
/// invented where <c>created_by</c> is null or names no account; the second path segment ignored (change comments of a project the caller
/// cannot open); and the gate confused with a write gate. The Java's tenancy group is <c>CrossCompany_</c> here, so no test name carries
/// the word the foundation filter matches on. Each test seeds two fresh companies, so another client's comments are another company's rows.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class CaseVersionEndpointTests : BothBackendsTest
{
    private CaseVersionWorld world = null!;
    private string lead = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;
    private string outsider = string.Empty;

    private CaseLifecycleWorld Crew => world.Crew;

    [SetUp]
    public async Task SeedTheHistories()
    {
        world = await new CaseVersionSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(Crew.Lead, Crew.Acme);
        viewer = await IssuedSessionAsync(Crew.Viewer, Crew.Acme);
        noGrant = await IssuedSessionAsync(Crew.NoGrant, Crew.Acme);
        outsider = await IssuedSessionAsync(Crew.Outsider, Crew.Umbra);
    }

    [Test]
    public async Task Listing_Should_ServeNewestFirst_When_TheRowsWereWrittenOutOfOrder()
    {
        var versions = await Api.Cases(lead).VersionsAsync(Crew.Banking, world.Historic, HttpStatusCode.OK, Cancellation);

        Assert.That(versions.Select(version => version.VersionNo), Is.EqualTo(new[] { 4, 3, 2 }), "written 3, 2, 4 so an unsorted query cannot come back right by accident");
    }

    [Test]
    public async Task Listing_Should_ServeTheGapAsAGap_When_TheCasePredatesTheWritePath()
    {
        var versions = await Api.Cases(lead).VersionsAsync(Crew.Banking, world.Historic, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(versions.Select(version => version.VersionNo), Does.Not.Contain(1), "a synthesized v1 would claim the pre-edit content was the post-edit content");
            Assert.That(versions, Has.Count.EqualTo(3));
        });
    }

    [Test]
    public async Task Listing_Should_ServeExactlyVersionOne_When_TheCaseWasCreatedThroughThePost()
    {
        var versions = await Api.Cases(lead).VersionsAsync(Crew.Banking, world.Created, HttpStatusCode.OK, Cancellation);

        Assert.That(versions.Select(version => version.VersionNo), Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public async Task Listing_Should_Answer200WithAnEmptyArray_When_TheCaseHasNoHistory()
    {
        var response = await Api.Cases(lead).VersionsRawAsync(Crew.Banking, world.Unversioned, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "404 here reads as the case having been deleted: " + response.Content);
        Assert.That(ApiClient.Body(response), Is.EqualTo("[]"));
    }

    [Test]
    public async Task Listing_Should_FillEveryContractFieldFromTheRow_When_TheNewestVersionIsRead()
    {
        var newest = (await Api.Cases(lead).VersionsAsync(Crew.Banking, world.Historic, HttpStatusCode.OK, Cancellation))[0];

        Assert.Multiple(() =>
        {
            Assert.That(newest.VersionNo, Is.EqualTo(4));
            Assert.That(newest.ChangeComment, Is.EqualTo("Reworded step 2"));
            Assert.That(newest.Pinned, Is.False);
            Assert.That(newest.CreatedAt, Is.EqualTo(CaseVersionSeeder.FirstWrite.AddDays(3)));
            Assert.That(newest.CreatedBy?.DisplayName, Is.EqualTo("A. Author"), "the membership name, not the account's canonical one (plan §6u)");
            Assert.That(newest.CreatedBy?.Email, Is.EqualTo($"author@{Crew.Acme:N}.test"));
        });
    }

    [Test]
    public async Task Listing_Should_ReadPinnedFromTheRow_When_VersionsAreMixed()
    {
        var versions = await Api.Cases(lead).VersionsAsync(Crew.Banking, world.Historic, HttpStatusCode.OK, Cancellation);

        Assert.That(versions.Select(version => version.Pinned), Is.EqualTo(new[] { false, true, false }), "nothing writes executions yet, so a hard-coded false would pass every other test");
    }

    [Test]
    public async Task Listing_Should_ServeNullAndNotAnEmptyString_When_AVersionHasNoChangeComment()
    {
        var oldest = (await Api.Cases(lead).VersionsAsync(Crew.Banking, world.Historic, HttpStatusCode.OK, Cancellation))[2];

        Assert.Multiple(() =>
        {
            Assert.That(oldest.VersionNo, Is.EqualTo(2));
            Assert.That(oldest.ChangeComment, Is.Null, "'' and null read identically in a panel and mean different things in the column");
        });
    }

    [Test]
    public async Task Listing_Should_LeaveTheSnapshotOut_When_VersionsAreListed()
    {
        var response = await Api.Cases(lead).VersionsRawAsync(Crew.Banking, world.Historic, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Body(response), Does.Not.Contain("snapshot"));
            Assert.That(ApiClient.Body(response), Does.Not.Contain("contentHash"));
            Assert.That(ApiClient.Body(response), Does.Not.Contain("What the case said at v4"));
        });
    }

    [Test]
    public async Task Authors_Should_ServeNull_When_NobodyRecordedTheAuthor()
    {
        var versions = await Api.Cases(lead).VersionsAsync(Crew.Banking, world.Unattributed, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(versions[1].VersionNo, Is.EqualTo(1));
            Assert.That(versions[1].CreatedBy, Is.Null, "inventing an author is a false claim about who changed a test");
        });
    }

    [Test]
    public async Task Authors_Should_ServeNullAndNotA500_When_CreatedByNamesNoAccount()
    {
        var versions = await Api.Cases(lead).VersionsAsync(Crew.Banking, world.Unattributed, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(versions[0].VersionNo, Is.EqualTo(2));
            Assert.That(versions[0].CreatedBy, Is.Null, "there is no foreign key from the column to app_user, so this row is a state the schema permits");
        });
    }

    [Test]
    public async Task Authors_Should_ResolveOnePersonIdentically_When_TheyWroteSeveralVersions()
    {
        var versions = await Api.Cases(lead).VersionsAsync(Crew.Banking, world.Historic, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(versions[0].CreatedBy, Is.EqualTo(versions[1].CreatedBy), "two renderings of one person on one panel is the grid-and-detail disagreement");
            Assert.That(versions[0].CreatedBy?.Id, Is.EqualTo(world.Author));
        });
    }

    [Test]
    public async Task Gate_Should_LetAViewerReadTheHistory_When_ItIsARead()
    {
        var versions = await Api.Cases(viewer).VersionsAsync(Crew.Banking, world.Historic, HttpStatusCode.OK, Cancellation);

        Assert.That(versions.Select(version => version.VersionNo), Is.EqualTo(new[] { 4, 3, 2 }), "project:read, held by all six roles: gating it on case:edit would hide history from the client's own stakeholder");
    }

    [Test]
    public async Task Gate_Should_Answer404WithNoBody_When_AMemberWithNoGrantReadsTheHistory()
    {
        var response = await Api.Cases(noGrant).VersionsRawAsync(Crew.Banking, world.Historic, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a 403 would confirm the project id names something real (§6t)");
        Assert.That(ApiClient.Body(response), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_AnswerTheSame404WithNoBody_When_TheProjectIsUngrantedForeignOrUnknown()
    {
        var ungranted = await Api.Cases(lead).VersionsRawAsync(Crew.Locked, world.Historic, Cancellation);
        var foreign = await Api.Cases(lead).VersionsRawAsync(Crew.UmbraBanking, world.Historic, Cancellation);
        var unknown = await Api.Cases(lead).VersionsRawAsync(Ids.NewId(), world.Historic, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ungranted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(ApiClient.Body(ungranted), Is.Empty);
            Assert.That(ApiClient.Body(foreign), Is.Empty);
            Assert.That(ApiClient.Body(unknown), Is.Empty);
        });
    }

    [Test]
    public async Task Gate_Should_Answer404WithNoBody_When_TheCaseIsInASiblingProject()
    {
        var response = await Api.Cases(lead).VersionsRawAsync(Crew.Banking, world.LockedCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "only the case query's own project predicate separates them");
        Assert.That(ApiClient.Body(response), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_Answer404WithNoBody_When_TheCaseIdIsUnknown()
    {
        var response = await Api.Cases(lead).VersionsRawAsync(Crew.Banking, Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(ApiClient.Body(response), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_Answer404ThoughTheRowsSurvive_When_TheCaseWasDeleted()
    {
        var response = await Api.Cases(lead).VersionsRawAsync(Crew.Banking, world.DeletedCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "kept because past runs pin the version they executed, not served as a live case's history");
        Assert.That((await CaseWrites.VersionsOfAsync(Crew.Acme, world.DeletedCase, Cancellation)).Count, Is.EqualTo(2));
    }

    [Test]
    public async Task Gate_Should_Answer200_When_TheRouteIsAskedAboutAReachableCase()
    {
        var response = await Api.Cases(lead).VersionsRawAsync(Crew.Banking, world.Historic, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "without this the 404s above pass as well against a path that is not mapped at all");
    }

    [Test]
    public async Task Gate_Should_Answer401_When_NoTokenIsSent()
    {
        var response = await Api.Cases(string.Empty).VersionsRawAsync(Crew.Banking, world.Historic, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task CrossCompany_Should_Answer404WithNoBody_When_TheOtherClientsCaseIsAskedThroughThisClientsProject()
    {
        var response = await Api.Cases(lead).VersionsRawAsync(Crew.Banking, world.UmbraCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(ApiClient.Body(response), Is.Empty);
    }

    [Test]
    public async Task CrossCompany_Should_Answer404_When_TheOtherClientsCaseIsAskedThroughItsOwnProject()
    {
        var response = await Api.Cases(lead).VersionsRawAsync(Crew.UmbraBanking, world.UmbraCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task CrossCompany_Should_ShowEachClientOnlyItsOwnHistory_When_TheOtherClientsLeadReads()
    {
        var own = await Api.Cases(outsider).VersionsAsync(Crew.UmbraBanking, world.UmbraCase, HttpStatusCode.OK, Cancellation);
        var ours = await Api.Cases(outsider).VersionsRawAsync(Crew.UmbraBanking, world.Historic, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(own.Select(version => version.VersionNo), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(ours.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test]
    public async Task CrossCompany_Should_NeverEchoTheOtherClientsComments_When_EveryCaseIsAskedThroughEveryProject()
    {
        var control = await Api.Cases(outsider).VersionsAsync(Crew.UmbraBanking, world.UmbraCase, HttpStatusCode.OK, Cancellation);
        var ofBanking = await Task.WhenAll(world.EveryCase.Select(caseId => Api.Cases(lead).VersionsRawAsync(Crew.Banking, caseId, Cancellation)));
        var ofLocked = await Task.WhenAll(world.EveryCase.Select(caseId => Api.Cases(lead).VersionsRawAsync(Crew.Locked, caseId, Cancellation)));
        var ofUmbra = await Task.WhenAll(world.EveryCase.Select(caseId => Api.Cases(lead).VersionsRawAsync(Crew.UmbraBanking, caseId, Cancellation)));

        var everyBody = ofBanking.Concat(ofLocked).Concat(ofUmbra).Select(ApiClient.Body).ToList();

        Assert.That(control.Select(version => version.ChangeComment), Has.All.Contain(CaseVersionSeeder.Confidential), "the comments are there to be leaked: a body that cannot contain them proves nothing");
        Assert.That(everyBody, Has.Count.EqualTo(21));
        Assert.That(everyBody, Has.None.Matches<string>(body => body.Contains(CaseVersionSeeder.Confidential, StringComparison.Ordinal)));
    }
}
