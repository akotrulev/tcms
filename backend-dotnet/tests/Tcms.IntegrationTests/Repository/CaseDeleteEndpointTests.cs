using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>DELETE /projects/{projectId}/cases/{caseId}</c> — soft, gated on <c>case:delete</c>, and not scoped to the author. Ported from
/// <c>backend/src/test/java/com/tcms/repository/CaseDeleteEndpointTest.java</c>, one .NET group of tests per Java nested class
/// (<c>Gate_</c>, <c>Authorship_</c>, <c>Effect_</c>).
/// </summary>
/// <remarks>
/// What the Java class caught: authorship reintroduced (a contributor who cannot clean up a colleague's duplicate); the delete widened
/// past the Viewer line; an unattributable row treated as special; a hard delete (past runs pin the version they executed); and a delete
/// that reaches across the two path segments. Each test seeds two fresh companies, so a case a test deletes is the test's own: where
/// the Java reset the tables between tests, a fresh company is the reset. Not in the Java class: nothing; the refusal tests assert their
/// status first, so a refusal that never happened cannot read as a row that survived.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class CaseDeleteEndpointTests : BothBackendsTest
{
    private CaseDeleteWorld world = null!;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;
    private string admin = string.Empty;

    private CaseLifecycleWorld Crew => world.Crew;

    [SetUp]
    public async Task SeedTheCases()
    {
        world = await new CaseDeleteSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(Crew.Lead, Crew.Acme);
        engineer = await IssuedSessionAsync(Crew.Engineer, Crew.Acme);
        viewer = await IssuedSessionAsync(Crew.Viewer, Crew.Acme);
        noGrant = await IssuedSessionAsync(Crew.NoGrant, Crew.Acme);
        admin = await IssuedSessionAsync(Crew.Admin, Crew.Acme);
    }

    [Test]
    public async Task Gate_Should_Answer204WithNoBody_When_ATestLeadDeletesAColleaguesCase()
    {
        var response = await Api.Cases(lead).DeleteRawAsync(Crew.Banking, world.ColleagueCase, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.That(ApiClient.Body(response), Is.Empty);
        });
    }

    [Test]
    public async Task Gate_Should_Answer403AndKeepTheCase_When_AViewerDeletes()
    {
        var response = await Api.Cases(viewer).DeleteRawAsync(Crew.Banking, world.EngineerCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.EngineerCase, "deleted_at", Cancellation), Is.Null, "a 403 that deleted anyway is worse than either answer alone");
    }

    [Test]
    public async Task Gate_Should_LetAViewerReadTheCase_When_TheViewersDeleteIsRefused()
    {
        var response = await Api.Cases(viewer).GetRawAsync(Crew.Banking, world.EngineerCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "without this the refusal passes as well against a route that does not exist");
    }

    [Test]
    public async Task Gate_Should_NameThePermissionAndNeverThePermissionKey_When_ADeleteIsForbidden()
    {
        var response = await Api.Cases(viewer).DeleteRawAsync(Crew.Banking, world.EngineerCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Body(response), Does.Not.Contain("case:delete"), "a key is not actionable by someone who cannot grant it to themselves");
            Assert.That(ApiClient.Body(response), Does.Contain("permission"));
        });
    }

    [Test]
    public async Task Gate_Should_Answer404WithNoBodyAndKeepTheCase_When_AMemberWithNoGrantDeletes()
    {
        var response = await Api.Cases(noGrant).DeleteRawAsync(Crew.Banking, world.EngineerCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "403 would confirm the project id names something real (§6t)");
        Assert.That(ApiClient.Body(response), Is.Empty);
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.EngineerCase, "deleted_at", Cancellation), Is.Null);
    }

    [Test]
    public async Task Gate_Should_AnswerTheSame404WithNoBody_When_TheProjectIsUngrantedForeignOrUnknown()
    {
        var ungranted = await Api.Cases(lead).DeleteRawAsync(Crew.Locked, world.EngineerCase, Cancellation);
        var foreign = await Api.Cases(lead).DeleteRawAsync(Crew.UmbraBanking, world.EngineerCase, Cancellation);
        var unknown = await Api.Cases(lead).DeleteRawAsync(Ids.NewId(), world.EngineerCase, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ungranted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the sibling project the lead holds no grant on");
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the other client's project");
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "an id naming nothing");
            Assert.That(ApiClient.Body(ungranted), Is.Empty);
            Assert.That(ApiClient.Body(foreign), Is.Empty);
            Assert.That(ApiClient.Body(unknown), Is.Empty);
        });
    }

    [Test]
    public async Task Gate_Should_Answer404AndKeepTheCase_When_TheCaseIsInAnotherProjectOfTheCompany()
    {
        var response = await Api.Cases(lead).DeleteRawAsync(Crew.Banking, world.LockedCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.LockedCase, "deleted_at", Cancellation), Is.Null, "only the case query's own project predicate separates them");
    }

    [Test]
    public async Task Gate_Should_Answer404AndKeepTheCase_When_TheCaseIsAnotherClients()
    {
        var response = await Api.Cases(lead).DeleteRawAsync(Crew.Banking, world.UmbraCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Umbra, world.UmbraCase, "deleted_at", Cancellation), Is.Null);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheCaseIdIsUnknown()
    {
        var response = await Api.Cases(lead).DeleteRawAsync(Crew.Banking, Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Gate_Should_Answer401_When_NoTokenIsSent()
    {
        var response = await Api.Cases(string.Empty).DeleteRawAsync(Crew.Banking, world.EngineerCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Authorship_Should_Answer204AndRetireTheCase_When_AnEngineerDeletesTheirOwn()
    {
        var response = await Api.Cases(engineer).DeleteRawAsync(Crew.Banking, world.EngineerCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.EngineerCase, "deleted_at", Cancellation), Is.Not.Null);
    }

    [Test]
    public async Task Authorship_Should_Answer204AndRetireTheCase_When_AnEngineerDeletesAColleaguesCase()
    {
        var response = await Api.Cases(engineer).DeleteRawAsync(Crew.Banking, world.ColleagueCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "case:delete is unqualified since V51: an authorship comparison written in code would refuse here");
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.ColleagueCase, "deleted_at", Cancellation), Is.Not.Null);
    }

    [Test]
    public async Task Authorship_Should_AttributeTheRemovalToTheDeleterAndNotTheAuthor_When_APeersCaseIsDeleted()
    {
        var response = await Api.Cases(engineer).DeleteRawAsync(Crew.Banking, world.ColleagueCase2, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.ColleagueCase2, "deleted_at", Cancellation), Is.Not.Null, "soft: the row survives, which is what makes the reversal recoverable");
            Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.ColleagueCase2, "updated_by", Cancellation), Is.EqualTo(Crew.Engineer.ToString("D")), "the actor");
            Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.ColleagueCase2, "created_by", Cancellation), Is.EqualTo(Crew.Colleague.ToString("D")), "the author stays");
        });
    }

    [Test]
    public async Task Authorship_Should_StillRefuseAndNameNoKey_When_AViewerDeletes()
    {
        var response = await Api.Cases(viewer).DeleteRawAsync(Crew.Banking, world.EngineerCase2, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.EngineerCase2, "deleted_at", Cancellation), Is.Null);
            Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Not.Contain("case:delete"));
        });
    }

    [Test]
    public async Task Authorship_Should_Answer204_When_TheCaseHasNoRecordedAuthor()
    {
        var response = await Api.Cases(engineer).DeleteRawAsync(Crew.Banking, world.OrphanCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "a gate still consulting the author refuses a case whose created_by is null");
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.OrphanCase, "deleted_at", Cancellation), Is.Not.Null);
    }

    [Test]
    public async Task Authorship_Should_Answer204_When_ATestLeadDeletesWhatTheEngineerWrote()
    {
        var response = await Api.Cases(lead).DeleteRawAsync(Crew.Banking, world.ColleagueCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "the tier above lost nothing");
    }

    [Test]
    public async Task Authorship_Should_Answer204_When_ACompanyAdminWhoIsAlsoATestEngineerDeletes()
    {
        var response = await Api.Cases(admin).DeleteRawAsync(Crew.Banking, world.EngineerCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
    }

    [Test]
    public async Task Effect_Should_SetDeletedAtAndKeepTheContent_When_ACaseIsDeleted()
    {
        var response = await Api.Cases(lead).DeleteRawAsync(Crew.Banking, world.EngineerCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.EngineerCase, "deleted_at", Cancellation), Is.Not.Null, "a past run pinned the version it executed");
            Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.EngineerCase, "title", Cancellation), Is.EqualTo("Engineer's case"));
            Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.EngineerCase, "updated_by", Cancellation), Is.EqualTo(Crew.Lead.ToString("D")));
        });
    }

    [Test]
    public async Task Effect_Should_Answer404OnTheDetail_When_TheCaseWasDeleted()
    {
        await Api.Cases(lead).GetAsync(Crew.Banking, world.EngineerCase, HttpStatusCode.OK, Cancellation);

        await Api.Cases(lead).DeleteAsync(Crew.Banking, world.EngineerCase, HttpStatusCode.NoContent, Cancellation);
        var after = await Api.Cases(lead).GetRawAsync(Crew.Banking, world.EngineerCase, Cancellation);

        Assert.That(after.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "offering edit, execute and link on a removed case is worse than saying it is gone");
    }

    [Test]
    public async Task Effect_Should_LeaveTheListWithExactlyOneRowLess_When_ACaseIsDeleted()
    {
        var before = await Api.Cases(lead).ListAsync(Crew.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);
        await Api.Cases(lead).DeleteAsync(Crew.Banking, world.EngineerCase, HttpStatusCode.NoContent, Cancellation);
        var after = await Api.Cases(lead).ListAsync(Crew.Banking, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(before.Items.Select(item => item.Id), Is.SupersetOf(new[] { world.EngineerCase, world.ColleagueCase }));
            Assert.That(after.Items.Select(item => item.Id), Does.Not.Contain(world.EngineerCase));
            Assert.That(after.Items.Select(item => item.Id), Is.SupersetOf(new[] { world.ColleagueCase, world.EngineerCase2 }));
            Assert.That(after.Total, Is.EqualTo(before.Total - 1));
        });
    }

    [Test]
    public async Task Effect_Should_Answer404TheSecondTime_When_ACaseIsDeletedTwice()
    {
        var first = await Api.Cases(lead).DeleteRawAsync(Crew.Banking, world.EngineerCase, Cancellation);
        var second = await Api.Cases(lead).DeleteRawAsync(Crew.Banking, world.EngineerCase, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "reporting success for a delete this request did not perform is the same untruth as a 201 on a replayed create");
        });
    }

    [Test]
    public async Task Effect_Should_LeaveTheSuiteAlone_When_ItsCaseIsDeleted()
    {
        await Api.Cases(lead).DeleteAsync(Crew.Banking, world.EngineerCase, HttpStatusCode.NoContent, Cancellation);

        Assert.That(await SuiteRows.DeletedAtAsync(Crew.Acme, Crew.Payments, Cancellation), Is.Null);
    }

    [Test]
    public async Task Effect_Should_AuditTheKeyAndTheEscapedTitle_When_ACaseIsDeleted()
    {
        await Api.Cases(lead).DeleteAsync(Crew.Banking, world.ColleagueCase, HttpStatusCode.NoContent, Cancellation);

        var audit = (await CaseWrites.AuditRowsAsync(Crew.Acme, Cancellation)).Single(row => row.Action == "case.deleted");

        Assert.Multiple(() =>
        {
            Assert.That(audit.ChangeString("title"), Is.EqualTo(CaseDeleteSeeder.ColleagueTitle), "a quote and a backslash concatenated raw make a malformed JSONB document");
            Assert.That(audit.ChangeString("key"), Is.EqualTo(CaseDeleteSeeder.ColleagueKey));
        });
    }

    [Test]
    public async Task Effect_Should_WriteNoAuditRow_When_TheDeleteIsRefused()
    {
        var response = await Api.Cases(viewer).DeleteRawAsync(Crew.Banking, world.EngineerCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That((await CaseWrites.AuditRowsAsync(Crew.Acme, Cancellation)).Select(row => row.Action), Does.Not.Contain("case.deleted"));
    }
}
