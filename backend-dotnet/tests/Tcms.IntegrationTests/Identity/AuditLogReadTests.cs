using System.Net;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// The audit trail's reader: three nullable actor shapes (no project, no person, no token), the refusal that is not an
/// empty page, and the paging that neither repeats nor skips a row. Ported from
/// <c>backend/src/test/java/com/tcms/identity/AuditLogReadTest.java</c>; its nested groups (TheProjectTrail, TheActors,
/// TheCompanyTrail, Paging) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// <para>Each test has its own ACME (projects ATLAS and BOREAL; a Company Admin, a Test Lead, a Test Engineer and a
/// departing Test Engineer on ATLAS; a CI token the lead owns) and RIVAL with its own admin, plus an account that is a
/// member of nothing. A fresh company is an empty trail, which the Java's <c>clearTrail</c> reset produced.</para>
/// <para>The Java wrote each act through <c>AuditEvent.record</c> (and a token act inside <c>TokenContext</c>); that
/// writer is not reachable from a test of the Java stack, so <see cref="Seed.AuditActAsync"/> writes the row it leaves:
/// the company, the project or none, the person or none, the token beside the person, one target, no changes.</para>
/// <para>One case is added: the anonymous <c>401</c> on both trails.</para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class AuditLogReadTests : BothBackendsTest
{
    private const string TokenName = "nightly-pipeline";
    private const string RivalAction = "rival.secret.act";

    private static readonly DateTimeOffset Base = new(2026, 8, 18, 9, 0, 0, TimeSpan.Zero);

    private Guid acme;
    private Guid atlas;
    private Guid boreal;
    private Guid rival;
    private Guid rivalProject;
    private Guid adminId;
    private Guid leadId;
    private Guid departedId;
    private Guid outsiderId;
    private Guid unaffiliatedId;
    private Guid ciToken;
    private string admin = string.Empty;
    private string lead = string.Empty;
    private string engineer = string.Empty;

    [SetUp]
    public async Task SeedTwoCompanies()
    {
        acme = await Seed.CompanyAsync(Cancellation);
        rival = await Seed.CompanyAsync(Cancellation);
        atlas = await Seed.NamedProjectAsync(acme, "ATL", "Atlas", Cancellation);
        boreal = await Seed.NamedProjectAsync(acme, "BOR", "Boreal", Cancellation);
        rivalProject = await Seed.NamedProjectAsync(rival, "RIV", "Rival Portal", Cancellation);
        adminId = await Seed.ActiveMemberAsync(acme, "audit-admin", "A. Admin", Cancellation);
        leadId = await Seed.ActiveMemberAsync(acme, "audit-lead", "L. Lead", Cancellation);
        var engineerId = await Seed.ActiveMemberAsync(acme, "audit-engineer", "E. Engineer", Cancellation);
        departedId = await Seed.ActiveMemberAsync(acme, "audit-departed", "D. Departed", Cancellation);
        outsiderId = await Seed.ActiveMemberAsync(rival, "audit-outsider", "O. Outsider", Cancellation);
        unaffiliatedId = await Seed.AccountAsync(NewAddress("audit-unaffiliated"), "unaffiliated", null, Cancellation);
        await Seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, adminId, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, leadId, atlas, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, engineerId, atlas, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, departedId, atlas, Cancellation);
        await Seed.CompanyReadBaselineAsync(acme, Cancellation);
        await Seed.CompanyGrantAsync(rival, RoleIds.CompanyAdmin, outsiderId, Cancellation);
        await Seed.CompanyReadBaselineAsync(rival, Cancellation);
        ciToken = await Seed.NamedApiTokenAsync(acme, leadId, RoleIds.TestEngineer, atlas, TokenName, Cancellation);
        admin = await IssuedSessionAsync(adminId, acme);
        lead = await IssuedSessionAsync(leadId, acme);
        engineer = await IssuedSessionAsync(engineerId, acme);
    }

    [Test]
    public async Task ProjectTrail_Should_ReturnThatProjectsActsNewestFirst_When_ThreeActsWereRecordedThere()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, leadId, "case.created", Base), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, atlas, leadId, "case.updated", Base.AddMinutes(1)), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, atlas, leadId, "case.approved", Base.AddMinutes(2)), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, boreal, leadId, "case.created", Base.AddMinutes(3)), Cancellation);

        var page = await Api.AuditEvents(admin).ProjectTrailAsync(atlas, AuditTrailQuery.None, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Total, Is.EqualTo(3));
            Assert.That(page.Items.Select(row => row.Action), Is.EqualTo(new[] { "case.approved", "case.updated", "case.created" }), "newest first");
        });
    }

    [Test]
    public async Task ProjectTrail_Should_LeaveOutACompanyScopeAct_When_ItsProjectIsNull()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.created", Base), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, null, adminId, "member.invited", Base.AddMinutes(1)), Cancellation);

        var page = await Api.AuditEvents(admin).ProjectTrailAsync(atlas, AuditTrailQuery.None, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Items.Select(row => row.Action), Is.EqualTo(new[] { "case.created" }), "`projectId = :id OR projectId IS NULL` folds the company's acts in");
            Assert.That(page.Total, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ProjectTrail_Should_RefuseRatherThanEmptyThePage_When_TheCallerLacksProjectAudit()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, leadId, "case.created", Base), Cancellation);

        var response = await Api.AuditEvents(engineer).ProjectTrailRawAsync(atlas, AuditTrailQuery.None, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "an empty page would say nothing happened here");
        Assert.That(response.Content, Does.Not.Contain("case.created"));
    }

    [Test]
    public async Task ProjectTrail_Should_AnswerNotFound_When_TheCallerCannotOpenTheProject()
    {
        var unreachable = await Api.AuditEvents(lead).ProjectTrailRawAsync(boreal, AuditTrailQuery.None, Cancellation);
        var reachable = await Api.AuditEvents(lead).ProjectTrailRawAsync(atlas, AuditTrailQuery.None, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(unreachable.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "403 would confirm the project exists");
            Assert.That(reachable.StatusCode, Is.EqualTo(HttpStatusCode.OK), reachable.Content);
        });
    }

    [Test]
    public async Task Actors_Should_NameBothThePersonAndTheCredential_When_TheActWasTokenDriven()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, leadId, "result.recorded", Base, ciToken), Cancellation);

        var row = (await Api.AuditEvents(admin).ProjectTrailAsync(atlas, AuditTrailQuery.None, Cancellation)).Items[0];

        Assert.Multiple(() =>
        {
            Assert.That(row.ActorUserId, Is.EqualTo(leadId), "the token's owner is answerable for it");
            Assert.That(row.ActorUserName, Is.EqualTo("L. Lead"));
            Assert.That(row.ActorTokenId, Is.EqualTo(ciToken));
            Assert.That(row.ActorTokenName, Is.EqualTo(TokenName));
        });
    }

    [Test]
    public async Task Actors_Should_AnswerNullsWithoutThrowing_When_AnUnattendedJobActed()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, null, "run.reaped", Base), Cancellation);

        var row = (await Api.AuditEvents(admin).ProjectTrailAsync(atlas, AuditTrailQuery.None, Cancellation)).Items[0];

        Assert.Multiple(() =>
        {
            Assert.That(row.ActorUserId, Is.Null);
            Assert.That(row.ActorUserName, Is.Null, "not the string Unknown: a placeholder is the screen inventing a fact");
            Assert.That(row.ActorTokenId, Is.Null);
            Assert.That(row.Action, Is.EqualTo("run.reaped"));
        });
    }

    [Test]
    public async Task Actors_Should_KeepAnOffboardedActorsName_When_TheirMembershipIsRemoved()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, departedId, "case.updated", Base), Cancellation);
        await Seed.MembershipStateAsync(acme, departedId, MembershipState.Removed, Cancellation);

        var row = (await Api.AuditEvents(admin).ProjectTrailAsync(atlas, AuditTrailQuery.None, Cancellation)).Items[0];

        Assert.Multiple(() =>
        {
            Assert.That(row.ActorUserId, Is.EqualTo(departedId));
            Assert.That(row.ActorUserName, Is.EqualTo("D. Departed"), "who did this must survive their leaving");
        });
    }

    [Test]
    public async Task Actors_Should_LoseOnlyTheName_When_TheActorIsAMemberOfNothing()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, unaffiliatedId, "case.deleted", Base), Cancellation);

        var row = (await Api.AuditEvents(admin).ProjectTrailAsync(atlas, AuditTrailQuery.None, Cancellation)).Items[0];

        Assert.Multiple(() =>
        {
            Assert.That(row.ActorUserId, Is.EqualTo(unaffiliatedId));
            Assert.That(row.ActorUserName, Is.Null);
            Assert.That(row.Action, Is.EqualTo("case.deleted"), "the row is still served");
        });
    }

    [Test]
    public async Task CompanyTrail_Should_IncludeCompanyAndProjectActs_When_ItIsTheSuperset()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.created", Base), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, boreal, adminId, "suite.created", Base.AddMinutes(1)), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, null, adminId, "member.invited", Base.AddMinutes(2)), Cancellation);

        var page = await Api.AuditEvents(admin).CompanyTrailAsync(AuditTrailQuery.None, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Items.Select(row => row.Action), Is.EqualTo(new[] { "member.invited", "suite.created", "case.created" }));
            Assert.That(page.Items[0].ProjectId, Is.Null, "the company-scope row no project trail can serve");
        });
    }

    [Test]
    public async Task CompanyTrail_Should_FilterNotGate_When_TheProjectIdIsUnknown()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.created", Base), Cancellation);

        var mine = await Api.AuditEvents(admin).CompanyTrailAsync(new AuditTrailQuery(ProjectId: atlas), Cancellation);
        var unknown = await Api.AuditEvents(admin).CompanyTrailAsync(new AuditTrailQuery(ProjectId: Ids.NewId()), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(mine.Items.Select(row => row.Action), Is.EqualTo(new[] { "case.created" }));
            Assert.That(unknown.Total, Is.Zero, "refusing an unknown id would report which project ids exist");
        });
    }

    [Test]
    public async Task CompanyTrail_Should_RefuseATestLead_When_TheyHoldProjectAuditAndNotAuditView()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, leadId, "case.created", Base), Cancellation);

        var projectTrail = await Api.AuditEvents(lead).ProjectTrailRawAsync(atlas, AuditTrailQuery.None, Cancellation);
        var companyTrail = await Api.AuditEvents(lead).CompanyTrailRawAsync(AuditTrailQuery.None, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(projectTrail.StatusCode, Is.EqualTo(HttpStatusCode.OK), projectTrail.Content);
            Assert.That(companyTrail.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "project:audit is not audit:view");
        });
    }

    [Test]
    public async Task CompanyTrail_Should_LeaveOutAnotherCompanysActs_When_ReadRaw()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.created", Base), Cancellation);
        await Seed.AuditActAsync(new AuditAct(rival, rivalProject, outsiderId, RivalAction, Base), Cancellation);

        var response = await Api.AuditEvents(admin).CompanyTrailRawAsync(AuditTrailQuery.None, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(response.Content, Does.Not.Contain(RivalAction));
            Assert.That(response.Content, Does.Not.Contain(rivalProject.ToString()));
            Assert.That(response.Content, Does.Not.Contain(outsiderId.ToString()));
            Assert.That(ApiClient.Deserialize<Tcms.IntegrationTests.Harness.Dtos.AuditEventPageDto>(response).Total, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Paging_Should_NeitherRepeatNorSkipARow_When_SixActsShareOneInstant()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.updated", Base), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.updated", Base), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.updated", Base), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.updated", Base), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.updated", Base), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.updated", Base), Cancellation);

        var first = await Api.AuditEvents(admin).ProjectTrailAsync(atlas, new AuditTrailQuery(Page: 0, Size: 3), Cancellation);
        var second = await Api.AuditEvents(admin).ProjectTrailAsync(atlas, new AuditTrailQuery(Page: 1, Size: 3), Cancellation);
        var both = first.Items.Concat(second.Items).Select(row => row.Id).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(first.Items, Has.Count.EqualTo(3));
            Assert.That(second.Items, Has.Count.EqualTo(3));
            Assert.That(both, Is.Unique, "without id DESC behind occurred_at DESC a row is served twice or not at all");
            Assert.That(both, Has.Count.EqualTo(6));
        });
    }

    [Test]
    public async Task Paging_Should_CountTheFilterNotThePage_When_FiveActsArePagedByTwo()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.updated", Base), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.updated", Base.AddSeconds(1)), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.updated", Base.AddSeconds(2)), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.updated", Base.AddSeconds(3)), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.updated", Base.AddSeconds(4)), Cancellation);

        var page = await Api.AuditEvents(admin).ProjectTrailAsync(atlas, new AuditTrailQuery(Page: 0, Size: 2), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Items, Has.Count.EqualTo(2));
            Assert.That(page.Total, Is.EqualTo(5), "the pager reads this");
            Assert.That(page.Size, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Paging_Should_MatchTheActionExactly_When_AnotherActionSharesItsPrefix()
    {
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.created", Base), Cancellation);
        await Seed.AuditActAsync(new AuditAct(acme, atlas, adminId, "case.created.bulk", Base.AddSeconds(1)), Cancellation);

        var page = await Api.AuditEvents(admin).ProjectTrailAsync(atlas, new AuditTrailQuery(Action: "case.created"), Cancellation);

        Assert.That(page.Items.Select(row => row.Action), Is.EqualTo(new[] { "case.created" }));
    }

    [Test]
    public async Task Should_AnswerUnauthorized_When_EitherTrailIsAskedAnonymously()
    {
        var companyTrail = await Api.AuditEvents(string.Empty).CompanyTrailRawAsync(AuditTrailQuery.None, Cancellation);
        var projectTrail = await Api.AuditEvents(string.Empty).ProjectTrailRawAsync(atlas, AuditTrailQuery.None, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(companyTrail.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "GET /audit-events");
            Assert.That(projectTrail.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "GET /projects/{id}/audit-events");
        });
    }
}
