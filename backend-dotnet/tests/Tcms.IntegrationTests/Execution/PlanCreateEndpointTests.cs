using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// <c>POST /projects/{projectId}/plans</c> over HTTP, against real Postgres with RLS in force, with the list and detail reads
/// that show what was created. Ported from <c>backend/src/test/java/com/tcms/execution/PlanCreateEndpointTest.java</c>, one
/// .NET group of tests per Java nested class (<c>Gate_</c>, <c>Created_</c>, <c>Scope_</c>, <c>Validation_</c>,
/// <c>Idempotency_</c>, <c>Isolation_</c>, <c>CompleteInOneRequest_</c>).
/// </summary>
/// <remarks>
/// What the Java class caught: the create gated like the read (every role reads plans); a scope item from a sibling project,
/// which the foreign key and RLS both accept; a retried create making a second plan; a refused create burning a key; a
/// created plan arriving approved. Each test seeds two fresh companies, so <c>TP-1</c> is the first plan a test makes, where
/// the Java reset the counter. Added to the Java class: the anonymous <c>401</c> of the create, the list and the detail.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class PlanCreateEndpointTests : BothBackendsTest
{
    private PlanWorld world = null!;
    private PlanSuites suites = null!;
    private Guid caseA;
    private Guid caseB;
    private Guid mobileCase;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTheTwoCompanies()
    {
        var seeder = new PlanSeeder(Seed);
        world = await seeder.SeedAsync("PC", Cancellation);
        suites = await seeder.SuitesAsync(world, Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        engineer = await IssuedSessionAsync(world.Engineer, world.Acme);
        viewer = await IssuedSessionAsync(world.Viewer, world.Acme);
        noGrant = await IssuedSessionAsync(world.NoGrant, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
        var flow = new PlanFlow(Api, Cancellation);
        caseA = await flow.CaseAsync(lead, world.Banking, suites.Refunds, "Refund the whole captured amount");
        caseB = await flow.CaseAsync(lead, world.Banking, suites.Spare, "Partial refund rounds correctly");
        mobileCase = await flow.CaseAsync(lead, world.Mobile, suites.Mobile, "Mobile login");
    }

    [Test]
    public async Task Gate_Should_Answer201_When_ATestLeadCreatesAPlan()
    {
        var created = await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("Release 4.3"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(created.Name, Is.EqualTo("Release 4.3"));
    }

    [Test]
    public async Task Gate_Should_Answer201_When_ATestEngineerCreatesAPlan()
    {
        var created = await Api.Plans(engineer).CreateJsonAsync(world.Banking, PlanBodies.New("Engineer's plan"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(created.Name, Is.EqualTo("Engineer's plan"), "plan:create is not the lead's alone");
    }

    [Test]
    public async Task Gate_Should_Answer403AndWriteNothing_When_AViewerWhoReadsTheListCreates()
    {
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);
        var read = await Api.Plans(viewer).ListRawAsync(world.Banking, false, Cancellation);

        var refused = await Api.Plans(viewer).CreateJsonRawAsync(world.Banking, PlanBodies.New("Not mine to make"), null, Cancellation);

        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK), "without the read a 403 passes as well against a route that does not exist");
        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Body(refused), Does.Not.Contain("plan:create"), "a key is not actionable by somebody who cannot grant it");
            Assert.That(await PlanRows.CountAsync(world.Acme, Cancellation), Is.Zero);
            Assert.That(await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Gate_Should_Answer404AndWriteNothing_When_AMemberWithNoGrantCreates()
    {
        var refused = await Api.Plans(noGrant).CreateJsonRawAsync(world.Banking, PlanBodies.New("Probe"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a 403 would confirm the project id names something real");
        Assert.That(await PlanRows.CountAsync(world.Acme, Cancellation), Is.Zero);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheOtherClientCreatesOrTheProjectIsAbsent()
    {
        var theirs = await Api.Plans(outsider).CreateJsonRawAsync(world.Banking, PlanBodies.New("Theirs"), null, Cancellation);
        var nowhere = await Api.Plans(lead).CreateJsonRawAsync(Ids.NewId(), PlanBodies.New("Nowhere"), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(theirs.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), theirs.Content);
            Assert.That(nowhere.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), nowhere.Content);
        });
    }

    [Test]
    public async Task Gate_Should_Answer403_When_AViewerSendsABodyThatWouldBeRefused()
    {
        var refused = await Api.Plans(viewer).CreateJsonRawAsync(world.Banking, PlanBodies.New(string.Empty), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "the permission is checked before the payload: " + refused.Content);
    }

    [Test]
    public async Task Gate_Should_Answer401_When_ACreateCarriesNoToken()
    {
        var refused = await Api.Plans(string.Empty).CreateJsonRawAsync(world.Banking, PlanBodies.New("Release 4.3"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Gate_Should_Answer401_When_TheListIsReadWithNoToken()
    {
        var refused = await Api.Plans(string.Empty).ListRawAsync(world.Banking, false, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Gate_Should_Answer401_When_APlanIsReadWithNoToken()
    {
        var refused = await Api.Plans(string.Empty).GetRawAsync(world.Banking, Ids.NewId(), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Created_Should_BeTp1ADraftAtVersion1WithItsLocation_When_TheFirstPlanIsCreated()
    {
        var response = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, PlanBodies.New("Release 4.3"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var plan = ApiClient.Deserialize<TestPlan>(response);
        Assert.Multiple(() =>
        {
            Assert.That(plan.Key, Is.EqualTo("TP-1"));
            Assert.That(plan.Name, Is.EqualTo("Release 4.3"));
            Assert.That(plan.Status, Is.EqualTo(TestPlanSummaryStatus.DRAFT), "approving is a different permission");
            Assert.That(plan.CurrentVersionNo, Is.EqualTo(1));
            Assert.That(plan.CaseCount, Is.Zero);
            Assert.That(new ServedJson(ApiClient.Body(response)).NullNames(), Does.Contain("passRate"), "null means not measured, never zero");
            Assert.That(ApiClient.Header(response, "Location"), Is.EqualTo($"/api/v1/projects/{world.Banking:D}/plans/{plan.Id:D}"));
        });
    }

    [Test]
    public async Task Created_Should_NumberPlansPerCompany_When_TwoProjectsCreateThem()
    {
        var first = await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("First"), null, HttpStatusCode.Created, Cancellation);
        var second = await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("Second"), null, HttpStatusCode.Created, Cancellation);
        var mobile = await Api.Plans(lead).CreateJsonAsync(world.Mobile, PlanBodies.New("Mobile"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.Key, Is.EqualTo("TP-1"));
            Assert.That(second.Key, Is.EqualTo("TP-2"));
            Assert.That(mobile.Key, Is.EqualTo("TP-3"), "another project of the company shares the counter");
        });
    }

    [Test]
    public async Task Created_Should_BeListedAndReadable_When_TheNextRequestAsksForIt()
    {
        var created = await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("Release 4.3"), null, HttpStatusCode.Created, Cancellation);

        var listed = await Api.Plans(lead).ListAsync(world.Banking, false, HttpStatusCode.OK, Cancellation);
        var read = await Api.Plans(lead).GetAsync(world.Banking, created.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(listed.Select(plan => plan.Id), Is.EqualTo(new[] { created.Id }));
            Assert.That(read.Id, Is.EqualTo(created.Id));
        });
    }

    [Test]
    public async Task Created_Should_TrimTheDescriptionAndKeepTheMilestone_When_TheyAreSent()
    {
        var body = PlanBodies.New("Release 4.3")
            .With("description", "  The 4.3 regression plan.  ")
            .With("milestoneName", "GA")
            .With("milestoneDate", "2026-09-01");

        var plan = await Api.Plans(lead).CreateJsonAsync(world.Banking, body, null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Description, Is.EqualTo("The 4.3 regression plan."));
            Assert.That(plan.MilestoneName, Is.EqualTo("GA"));
            Assert.That(plan.MilestoneDate?.Date, Is.EqualTo(new DateTime(2026, 9, 1)));
        });
    }

    [Test]
    public async Task Created_Should_StoreBlanksAsNull_When_TheOptionalFieldsAreWhitespace()
    {
        var body = PlanBodies.New("Blank").With("description", "   ").With("milestoneName", string.Empty);

        var plan = await Api.Plans(lead).CreateJsonAsync(world.Banking, body, null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Description, Is.Null, "whitespace stored as-is renders as a paragraph nobody wrote");
            Assert.That(plan.MilestoneName, Is.Null);
        });
    }

    [Test]
    public async Task Created_Should_ServeEmptyCriteriaOverNullColumns_When_NoneAreSent()
    {
        var plan = await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("Release 4.3"), null, HttpStatusCode.Created, Cancellation);

        var stored = await PlanRows.CriteriaAsync(world.Acme, plan.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(plan.EntryCriteria, Is.Empty);
            Assert.That(plan.ExitCriteria, Is.Empty);
            Assert.That(stored, Is.EqualTo(new StoredCriteria(null, null)), "the wire says none; the column says nobody has decided");
        });
    }

    [Test]
    public async Task Created_Should_ServeTheProjectsConfigurations_When_APlanIsCreated()
    {
        var plan = await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("Release 4.3"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(plan.Configurations, Is.Not.Empty);
        Assert.That(plan.Configurations[0].IsDefault, Is.True);
    }

    [Test]
    public async Task Created_Should_WriteOneAuditRowNamingTheKeyAndScopeSize_When_APlanIsCreated()
    {
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);
        var body = PlanBodies.New("Release \"4.3\"\\GA").With("suiteIds", new[] { suites.Payments });

        await Api.Plans(lead).CreateJsonAsync(world.Banking, body, null, HttpStatusCode.Created, Cancellation);

        var rows = await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation);
        Assert.That(rows.Select(row => row.Action), Is.EqualTo(new[] { "plan.created" }));
        Assert.Multiple(() =>
        {
            Assert.That(rows[0].ChangeString("key"), Is.EqualTo("TP-1"));
            Assert.That(rows[0].Change("scopeItems"), Is.EqualTo("1"));
        });
    }

    [Test]
    public async Task Scope_Should_ExpandASuiteAndCountACaseOnce_When_TheArmsOverlap()
    {
        var body = PlanBodies.New("Release 4.3")
            .With("suiteIds", new[] { suites.Payments })
            .With("caseIds", new[] { caseB, caseA });

        var plan = await Api.Plans(lead).CreateJsonAsync(world.Banking, body, null, HttpStatusCode.Created, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(plan.CaseCount, Is.EqualTo(2));
            Assert.That(await PlanRows.ScopeItemCountAsync(world.Acme, plan.Id, Cancellation), Is.EqualTo(3L));
        });
    }

    [Test]
    public async Task Scope_Should_WriteOneScopeItem_When_TheRequestRepeatsAnId()
    {
        var body = PlanBodies.New("Release 4.3").With("caseIds", new[] { caseA, caseA, caseA });

        var plan = await Api.Plans(lead).CreateJsonAsync(world.Banking, body, null, HttpStatusCode.Created, Cancellation);

        Assert.That(await PlanRows.ScopeItemCountAsync(world.Acme, plan.Id, Cancellation), Is.EqualTo(1L));
    }

    [Test]
    public async Task Scope_Should_Answer400OnSuiteIds_When_TheSuiteBelongsToASiblingProject()
    {
        var body = PlanBodies.New("Release 4.3").With("suiteIds", new[] { suites.Mobile });

        var refused = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("suiteIds"));
        Assert.That(await PlanRows.CountAsync(world.Acme, Cancellation), Is.Zero);
    }

    [Test]
    public async Task Scope_Should_Answer400OnCaseIds_When_TheCaseBelongsToASiblingProject()
    {
        var body = PlanBodies.New("Release 4.3").With("caseIds", new[] { mobileCase });

        var refused = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("caseIds"));
    }

    [Test]
    public async Task Scope_Should_Answer400_When_TheCaseIsDeleted()
    {
        await Seed.SoftDeleteCaseAsync(world.Acme, caseB, Cancellation);
        var body = PlanBodies.New("Release 4.3").With("caseIds", new[] { caseB });

        var refused = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
    }

    [Test]
    public async Task Scope_Should_Answer400_When_TheSuiteIdNamesNothing()
    {
        var body = PlanBodies.New("Release 4.3").With("suiteIds", new[] { Ids.NewId() });

        var refused = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "without the pre-check this is a foreign-key violation, a 500: " + refused.Content);
    }

    [Test]
    public async Task Scope_Should_Answer201WithNoCases_When_TheScopeIsEmpty()
    {
        var plan = await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("Just named"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(plan.CaseCount, Is.Zero);
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task Validation_Should_Answer400OnName_When_TheNameIsBlank(string name)
    {
        var refused = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, PlanBodies.New(name), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("name"));
    }

    [Test]
    public async Task Validation_Should_Answer400OnName_When_TheNameIs201Characters()
    {
        var refused = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, PlanBodies.New(new string('n', 201)), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("name"));
    }

    [Test]
    public async Task Validation_Should_Answer400OnDescription_When_ItIs2001Characters()
    {
        var body = PlanBodies.New("Fine").With("description", new string('d', 2001));

        var refused = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("description"));
    }

    [Test]
    public async Task Validation_Should_Answer400OnMilestoneName_When_ItIs201Characters()
    {
        var body = PlanBodies.New("Fine").With("milestoneName", new string('m', 201));

        var refused = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("milestoneName"));
    }

    [Test]
    public async Task Validation_Should_BurnNoKey_When_CreatesAreRefused()
    {
        var first = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, PlanBodies.New(string.Empty), null, Cancellation);
        var second = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, PlanBodies.New(string.Empty), null, Cancellation);
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), first.Content);
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), second.Content);

        var created = await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("Finally"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(created.Key, Is.EqualTo("TP-1"), "allocating before validating would leave a hole per refused attempt");
    }

    [Test]
    public async Task Validation_Should_WriteNoPlanAndNoAuditRow_When_TheCreateIsRefused()
    {
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);
        var body = PlanBodies.New(string.Empty).With("caseIds", new[] { caseA });

        var refused = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await PlanRows.CountAsync(world.Acme, Cancellation), Is.Zero);
            Assert.That(await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Idempotency_Should_Answer200WithTheSamePlanAndNoLocation_When_TheKeyIsRetried()
    {
        var first = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, PlanBodies.New("Release 4.3"), "intent-1", Cancellation);
        var second = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, PlanBodies.New("Release 4.3"), "intent-1", Cancellation);

        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a client can tell 'I made this' from 'I already had this': " + second.Content);
        var replayed = ApiClient.Deserialize<TestPlan>(second);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(replayed.Id, Is.EqualTo(ApiClient.Deserialize<TestPlan>(first).Id));
            Assert.That(replayed.Key, Is.EqualTo("TP-1"));
            Assert.That(ApiClient.Header(second, "Location"), Is.Null, "nothing was created by this request");
            Assert.That(await PlanRows.CountAsync(world.Acme, Cancellation), Is.EqualTo(1L));
        });
    }

    [Test]
    public async Task Idempotency_Should_AnswerTheOriginalPlan_When_TheRetriedBodyHasDrifted()
    {
        var first = await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("Release 4.3"), "intent-2", HttpStatusCode.Created, Cancellation);

        var retried = await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New(string.Empty), "intent-2", HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(retried.Name, Is.EqualTo("Release 4.3"));
            Assert.That(retried.Id, Is.EqualTo(first.Id));
        });
    }

    [Test]
    public async Task Idempotency_Should_MakeAPlanEachTime_When_TheKeysDifferOrAreAbsent()
    {
        await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("A"), "intent-a", HttpStatusCode.Created, Cancellation);
        await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("B"), "intent-b", HttpStatusCode.Created, Cancellation);
        await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("C"), null, HttpStatusCode.Created, Cancellation);
        await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("D"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(await PlanRows.CountAsync(world.Acme, Cancellation), Is.EqualTo(4L));
    }

    [Test]
    public async Task Idempotency_Should_MakeItsOwnPlan_When_TheSameKeyIsUsedInAnotherProject()
    {
        await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("Banking"), "shared", HttpStatusCode.Created, Cancellation);
        await Api.Plans(lead).CreateJsonAsync(world.Mobile, PlanBodies.New("Mobile"), "shared", HttpStatusCode.Created, Cancellation);

        Assert.That(await PlanRows.CountAsync(world.Acme, Cancellation), Is.EqualTo(2L));
    }

    [Test]
    public async Task Idempotency_Should_Answer400OnTheHeader_When_TheKeyIs201Characters()
    {
        var refused = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, PlanBodies.New("Release 4.3"), new string('k', 201), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("Idempotency-Key"));
        Assert.That(await PlanRows.CountAsync(world.Acme, Cancellation), Is.Zero);
    }

    [Test]
    public async Task Isolation_Should_GiveEachCompanyItsOwnTp1AndHideTheOthers_When_BothCreate()
    {
        var acmes = await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("Acme's"), null, HttpStatusCode.Created, Cancellation);
        var umbras = await Api.Plans(outsider).CreateJsonAsync(world.UmbraBanking, PlanBodies.New("Umbra's"), null, HttpStatusCode.Created, Cancellation);

        var across = await Api.Plans(outsider).GetRawAsync(world.Banking, acmes.Id, Cancellation);
        var listed = await Api.Plans(outsider).ListAsync(world.UmbraBanking, false, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(acmes.Key, Is.EqualTo("TP-1"));
            Assert.That(umbras.Key, Is.EqualTo("TP-1"), "keys are per company, so the collision is the design working");
            Assert.That(across.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), across.Content);
            Assert.That(listed.Select(plan => plan.Id), Is.EqualTo(new[] { umbras.Id }));
        });
    }

    [Test]
    public async Task Isolation_Should_KeepTheCallersCompany_When_TheBodyNamesAnother()
    {
        var body = PlanBodies.New("Release 4.3").With("companyId", world.Umbra);

        var created = await Api.Plans(lead).CreateJsonAsync(world.Banking, body, null, HttpStatusCode.Created, Cancellation);

        Assert.That(await PlanRows.ColumnAsync(world.Acme, created.Id, "company_id", Cancellation), Is.EqualTo(world.Acme.ToString("D")));
    }

    [Test]
    public async Task CompleteInOneRequest_Should_StoreAndServeTheCriteria_When_TheCreateCarriesThem()
    {
        var body = PlanBodies.New("Release 4.3")
            .With("entryCriteria", new[] { PlanBodies.Criterion("pass_rate", ">=", 90, null) })
            .With("exitCriteria", new[] { PlanBodies.Criterion("coverage", ">=", 80, null) });

        var plan = await Api.Plans(lead).CreateJsonAsync(world.Banking, body, null, HttpStatusCode.Created, Cancellation);

        var stored = await PlanRows.CriteriaAsync(world.Acme, plan.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(plan.EntryCriteria.Select(criterion => criterion.Metric), Is.EqualTo(new[] { "pass_rate" }));
            Assert.That(plan.ExitCriteria, Has.Count.EqualTo(1));
            Assert.That(stored.Entry, Is.Not.Null);
            Assert.That(stored.Exit, Is.Not.Null);
        });
    }

    [Test]
    public async Task CompleteInOneRequest_Should_KeepTheProseTagAndSection_When_TheCreateCarriesThem()
    {
        var section = new CaseBody().With("name", "Refunds").With("suiteIds", new[] { suites.Payments }).With("position", 0);
        var body = PlanBodies.New("Release 4.3")
            .With("scopeText", "Payments and refunds.")
            .With("outOfScopeText", "Anything behind the partner API.")
            .With("tags", new[] { "smoke" })
            .With("sections", new[] { section });

        var plan = await Api.Plans(lead).CreateJsonAsync(world.Banking, body, null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(plan.ScopeText, Is.EqualTo("Payments and refunds."));
            Assert.That(plan.OutOfScopeText, Is.EqualTo("Anything behind the partner API."));
            Assert.That(plan.Tags, Has.Count.EqualTo(1));
            Assert.That(plan.Sections.Select(served => served.Name), Is.EqualTo(new[] { "Refunds" }));
        });
    }

    [Test]
    public async Task CompleteInOneRequest_Should_Answer400OnExitCriteria_When_TheMetricIsUnknown()
    {
        var body = PlanBodies.New("Release 4.3").With("exitCriteria", new[] { PlanBodies.Criterion("vibes", ">=", 90, null) });

        var refused = await Api.Plans(lead).CreateJsonRawAsync(world.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("exitCriteria"));
    }

    [Test]
    public async Task CompleteInOneRequest_Should_LeaveEveryOptionalUnset_When_NoneAreSent()
    {
        var plan = await Api.Plans(lead).CreateJsonAsync(world.Banking, PlanBodies.New("Release 4.4"), null, HttpStatusCode.Created, Cancellation);

        var stored = await PlanRows.CriteriaAsync(world.Acme, plan.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(plan.EntryCriteria, Is.Empty);
            Assert.That(plan.ScopeText, Is.Null);
            Assert.That(stored, Is.EqualTo(new StoredCriteria(null, null)));
        });
    }
}
