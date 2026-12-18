using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// <c>POST /projects/{projectId}/runs</c> and the executions it materializes. Ported from
/// <c>backend/src/test/java/com/tcms/execution/RunCreateEndpointTest.java</c>, one .NET group of tests per Java nested class
/// (<c>Gate_</c>, <c>Materialization_</c>, <c>Scope_</c>, <c>TheRun_</c>, <c>Git_</c>, <c>Validation_</c>, <c>Idempotency_</c>,
/// <c>Gating_</c>).
/// </summary>
/// <remarks>
/// What the Java class caught: a version pin resolved late, a run created with no checklist, a release sort key left null or
/// disagreeing with the release, a retry materializing a second checklist, and <c>run:create</c> narrowed to humans. Each test
/// seeds two fresh companies, the reset the Java made between tests. Differs from the Java class: a plan is created by the test
/// that needs one; its check that Payments files nothing is a guard inside the suite-arm test, not a test of its own, which would
/// read the database alone; and the review-impact test asks <c>GET …/settings/review-impact</c>, where the Java called the gate's
/// component with hand-built settings. Added: the anonymous <c>401</c> of the four run operations.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class RunCreateEndpointTests : BothBackendsTest
{
    private RunWorld world = null!;
    private PlanWorld people = null!;
    private PlanSuites suites = null!;
    private RunCases cases = null!;
    private RunFlow flow = null!;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;
    private string outsider = string.Empty;
    private string robot = string.Empty;

    [SetUp]
    public async Task SeedTheProjects()
    {
        world = await new RunSeeder(Seed, RunRows).SeedAsync("RC", Cancellation);
        people = world.People;
        suites = world.Suites;
        lead = await IssuedSessionAsync(people.Lead, people.Acme);
        engineer = await IssuedSessionAsync(people.Engineer, people.Acme);
        viewer = await IssuedSessionAsync(people.Viewer, people.Acme);
        noGrant = await IssuedSessionAsync(people.NoGrant, people.Acme);
        outsider = await IssuedSessionAsync(people.Outsider, people.Umbra);
        robot = await IssuedSessionAsync(world.Robot, people.Acme);
        flow = new RunFlow(Api, Seed, Cancellation);
        cases = await flow.CasesAsync(world, lead, outsider);
    }

    [Test]
    public async Task Gate_Should_Answer201_When_ALeadAndAnEngineerCreateRuns()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);

        var first = await Api.Runs(lead).CreateRawAsync(people.Banking, RunBodies.FromPlan("Regression", plan), null, Cancellation);
        var second = await Api.Runs(engineer).CreateRawAsync(people.Banking, RunBodies.FromPlan("Second pass", plan), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Created), second.Content);
        });
    }

    [Test]
    public async Task Gate_Should_Answer201_When_AnAutomationServiceCreatesARun()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);

        var created = await Api.Runs(robot).CreateRawAsync(people.Banking, RunBodies.FromPlan("Nightly", plan), null, Cancellation);

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), "project:read is the visibility precondition: " + created.Content);
        Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.EqualTo(1));
    }

    [Test]
    public async Task Gate_Should_LetAViewerReadRunsAndAnswer403WithNothingWritten_When_TheViewerCreates()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);
        var read = await Api.Runs(viewer).ListRawAsync(people.Banking, Cancellation);

        var refused = await Api.Runs(viewer).CreateRawAsync(people.Banking, RunBodies.FromPlan("Not mine", plan), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK), read.Content);
            Assert.That(ApiClient.Body(refused), Does.Not.Contain("run:create"));
            Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.Zero);
            Assert.That(await RunRows.ExecutionCountAsync(people.Acme, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheProjectIsUnreachableOrAbsent()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);

        var ungranted = await Api.Runs(noGrant).CreateRawAsync(people.Banking, RunBodies.FromPlan("Probe", plan), null, Cancellation);
        var otherClient = await Api.Runs(outsider).CreateRawAsync(people.Banking, RunBodies.FromPlan("Theirs", plan), null, Cancellation);
        var absent = await Api.Runs(lead).CreateRawAsync(Ids.NewId(), RunBodies.FromPlan("Nowhere", plan), null, Cancellation);

        Assert.That(ungranted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "no grant: " + ungranted.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(otherClient.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the other client: " + otherClient.Content);
            Assert.That(absent.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "an absent project: " + absent.Content);
            Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Gate_Should_Answer403BeforeReadingThePayload_When_AViewerSendsABadBody()
    {
        var body = RunBodies.FromPlan(string.Empty, Ids.NewId());

        var refused = await Api.Runs(viewer).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(
            refused.StatusCode,
            Is.EqualTo(HttpStatusCode.Forbidden),
            "a 400 would tell a refused caller whether a plan id names a live row: " + refused.Content);
    }

    [Test]
    public async Task Gate_Should_Answer401_When_ACreateCarriesNoToken()
    {
        var body = RunBodies.OnCases("Anonymous", cases.CaseA);

        var refused = await Api.Runs(string.Empty).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Gate_Should_Answer401_When_TheListCarriesNoToken()
    {
        var refused = await Api.Runs(string.Empty).ListRawAsync(people.Banking, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Gate_Should_Answer401_When_ARunReadCarriesNoToken()
    {
        var refused = await Api.Runs(string.Empty).GetRawAsync(people.Banking, Ids.NewId(), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Gate_Should_Answer401_When_AStatusMoveCarriesNoToken()
    {
        var refused = await Api.Runs(string.Empty).SetStatusRawAsync(people.Banking, Ids.NewId(), RunBodies.Status("ABORTED"), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Materialization_Should_GiveOneExecutionPerCaseInTheExpandedScope_When_TheRunComesFromAPlan()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);

        var run = await flow.RunAsync(lead, people.Banking, RunBodies.FromPlan("Regression 4.3", plan));

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(
                await RunRows.CaseIdsOfAsync(people.Acme, run.Id, Cancellation), Is.EquivalentTo(new[] { cases.CaseA, cases.CaseB }));
            Assert.That(run.Counts.Total, Is.EqualTo(2));
            Assert.That(run.Counts.NotRun, Is.EqualTo(2), "nothing has been recorded");
        });
    }

    [Test]
    public async Task Materialization_Should_ServeTheUnexecutedChecklist_When_TheRunIsReadStraightAfterwards()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);
        var run = await flow.RunAsync(lead, people.Banking, RunBodies.FromPlan("Regression", plan));

        var response = await Api.Runs(lead).GetRawAsync(people.Banking, run.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<TestRunDetail>(response).Executions, Has.Count.EqualTo(2));
            Assert.That(
                new ServedJson(ApiClient.Body(response)).NullNamesOfElementAt("executions", 0),
                Is.SupersetOf(new[] { "status", "executedBy", "executedAt" }),
                "no verdict yet, which is what makes the first recording a submit and not an amend");
        });
    }

    [Test]
    public async Task Materialization_Should_PinTheCurrentVersion_When_TheCaseWasEditedBeforeTheRun()
    {
        await flow.EditToVersionTwoAsync(lead, people.Banking, suites.Refunds, cases.CaseA);

        var run = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("After the edit", cases.CaseA));
        var execution = await flow.FirstExecutionAsync(lead, people.Banking, run.Id);

        Assert.Multiple(() =>
        {
            Assert.That(execution.CaseVersionNo, Is.EqualTo(2));
            Assert.That(execution.CaseTitle, Is.EqualTo("Rewritten before the run"));
        });
    }

    [Test]
    public async Task Materialization_Should_HoldThePin_When_TheCaseIsEditedAfterTheRun()
    {
        var run = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Before the edit", cases.CaseA));
        await flow.EditToVersionTwoAsync(lead, people.Banking, suites.Refunds, cases.CaseA);

        var execution = await flow.FirstExecutionAsync(lead, people.Banking, run.Id);

        Assert.Multiple(() =>
        {
            Assert.That(execution.CaseVersionNo, Is.EqualTo(1), "a version resolved at read time answers 2");
            Assert.That(execution.CaseTitle, Is.EqualTo("Refund the whole captured amount"));
        });
    }

    [Test]
    public async Task Materialization_Should_NarrowToTheNamedCases_When_ExplicitIdsAccompanyAPlan()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);
        var body = RunBodies.FromPlan("Narrowed pass", plan).With("caseIds", new[] { cases.CaseB });

        var run = await flow.RunAsync(lead, people.Banking, body);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await RunRows.CaseIdsOfAsync(people.Acme, run.Id, Cancellation), Is.EqualTo(new[] { cases.CaseB }));
            Assert.That(
                await RunRows.ColumnAsync(people.Acme, run.Id, "plan_id", Cancellation),
                Is.EqualTo(plan.ToString("D")),
                "the association is kept, so this reads as a short run and not a lost plan");
        });
    }

    [Test]
    public async Task Materialization_Should_LeaveADeletedCaseOff_When_ThePlanScopeStillNamesIt()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);
        await Seed.SoftDeleteCaseAsync(people.Acme, cases.CaseB, Cancellation);

        var run = await flow.RunAsync(lead, people.Banking, RunBodies.FromPlan("After the delete", plan));

        Assert.That(await RunRows.CaseIdsOfAsync(people.Acme, run.Id, Cancellation), Is.EqualTo(new[] { cases.CaseA }));
    }

    [Test]
    public async Task Materialization_Should_PutTheAssigneeOnEveryExecution_When_OneIsNamed()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);
        var assigned = await flow.RunAsync(
            lead, people.Banking, RunBodies.FromPlan("Assigned", plan).With("assigneeId", people.Engineer));
        var unassigned = await flow.RunAsync(lead, people.Banking, RunBodies.FromPlan("Unassigned", plan));

        var assignedRows = await flow.ExecutionsAsync(lead, people.Banking, assigned.Id);
        var unassignedRow = await flow.FirstExecutionAsync(lead, people.Banking, unassigned.Id);

        Assert.That(assignedRows, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(assignedRows.Select(row => row.Assignee?.Id), Is.All.EqualTo(people.Engineer));
            Assert.That(unassignedRow.Assignee, Is.Null, "a run the team picks up from is the ordinary case");
        });
    }

    [Test]
    public async Task Scope_Should_ResolveTheSuiteByMembership_When_TheSuiteClaimsByTagAndFilesNothing()
    {
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await RunRows.FiledInAsync(people.Acme, suites.Payments, Cancellation), Is.Empty, "the fixture's non-vacuity");
            Assert.That(await RunRows.FiledInAsync(people.Acme, suites.Refunds, Cancellation), Is.EqualTo(new[] { cases.CaseA }));
        });

        var run = await flow.RunAsync(lead, people.Banking, RunBodies.OnScope("Payments pass", [], [suites.Payments], []));

        Assert.That(await RunRows.CaseIdsOfAsync(people.Acme, run.Id, Cancellation), Is.EqualTo(new[] { cases.CaseA }));
    }

    [Test]
    public async Task Scope_Should_ResolveTheCasesCarryingIt_When_ATagIsNamed()
    {
        var body = RunBodies.OnScope("Everything tagged refunds", [], [], ["refunds"]);

        var run = await flow.RunAsync(lead, people.Banking, body);

        Assert.That(await RunRows.CaseIdsOfAsync(people.Acme, run.Id, Cancellation), Is.EqualTo(new[] { cases.CaseA }));
    }

    [Test]
    public async Task Scope_Should_UnionAndDeduplicateTheArms_When_AllThreeAreNamed()
    {
        var body = RunBodies.OnScope("Everything", [cases.CaseA], [suites.Spare], ["refunds"]);

        var run = await flow.RunAsync(lead, people.Banking, body);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(
                await RunRows.CaseIdsOfAsync(people.Acme, run.Id, Cancellation), Is.EquivalentTo(new[] { cases.CaseA, cases.CaseB }));
            Assert.That(await RunRows.ExecutionCountAsync(people.Acme, Cancellation), Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Scope_Should_ReplaceThePlansScope_When_AnArmAccompaniesAPlan()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);
        var body = RunBodies.FromPlan("Narrowed to the tagged ones", plan).With("tags", new[] { "refunds" });

        var run = await flow.RunAsync(lead, people.Banking, body);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await RunRows.CaseIdsOfAsync(people.Acme, run.Id, Cancellation), Is.EqualTo(new[] { cases.CaseA }));
            Assert.That(await RunRows.ColumnAsync(people.Acme, run.Id, "plan_id", Cancellation), Is.EqualTo(plan.ToString("D")));
        });
    }

    [Test]
    public async Task Scope_Should_ResolveOnce_When_ACaseIsTaggedAfterTheRun()
    {
        var run = await flow.RunAsync(lead, people.Banking, RunBodies.OnScope("Tagged now", [], [], ["refunds"]));

        await Seed.CaseTagAsync(people.Acme, cases.CaseB, "refunds", Cancellation);

        Assert.That(await RunRows.CaseIdsOfAsync(people.Acme, run.Id, Cancellation), Is.EqualTo(new[] { cases.CaseA }));
    }

    [Test]
    public async Task Scope_Should_AcceptAnUnknownTag_When_AnotherTagMatches()
    {
        var body = RunBodies.OnScope("Refunds and whatever", [], [], ["refunds", "never-used-by-anybody"]);

        var run = await flow.RunAsync(lead, people.Banking, body);

        Assert.That(await RunRows.CaseIdsOfAsync(people.Acme, run.Id, Cancellation), Is.EqualTo(new[] { cases.CaseA }));
    }

    [Test]
    public async Task Scope_Should_Answer400OnTags_When_TheOnlyTagMatchesNothing()
    {
        var body = RunBodies.OnScope("Typo", [], [], ["refnuds"]);

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("tags"));
            Assert.That(ApiClient.ErrorFields(refused), Does.Not.Contain("caseIds"), "that is a control the caller never touched");
            Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Scope_Should_NameEveryArmUsed_When_AllOfThemResolveToNothing()
    {
        await Seed.SoftDeleteCaseAsync(people.Acme, cases.CaseB, Cancellation);
        var body = RunBodies.OnScope("Nothing left", [], [suites.Spare], ["refnuds"]);

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Is.SupersetOf(new[] { "suiteIds", "tags" }));
    }

    [Test]
    public async Task Scope_Should_Answer400_When_TheOnlyTaggedCaseIsDeleted()
    {
        await Seed.SoftDeleteCaseAsync(people.Acme, cases.CaseA, Cancellation);
        var body = RunBodies.OnScope("Gone", [], [], ["refunds"]);

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "case_tag rows outlive a soft delete: " + refused.Content);
    }

    [Test]
    public async Task Scope_Should_Answer400OnSuiteIds_When_TheSuiteIsASiblingProjects()
    {
        var body = RunBodies.OnScope("Wrong suite", [], [suites.Mobile], []);

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("suiteIds"));
            Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Scope_Should_Answer400OnSuiteIds_When_TheSuiteNamesNothing()
    {
        var body = RunBodies.OnScope("Ghost", [], [Ids.NewId()], []);

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("suiteIds"));
    }

    [Test]
    public async Task Scope_Should_Answer400OnTags_When_ATagIsLongerThanATagCanBe()
    {
        var body = RunBodies.OnScope("Too long", [], [], [new string('t', 61)]);

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("tags"));
    }

    [Test]
    public async Task Scope_Should_TrimTags_When_TheyArePastedWithSpaces()
    {
        var body = RunBodies.OnScope("Pasted", [], [], ["  refunds  "]);

        var created = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), created.Content);
    }

    [Test]
    public async Task TheRun_Should_BeNotStartedManualAndKeyedTr1_When_ItIsCreated()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);

        var response = await Api.Runs(lead).CreateRawAsync(people.Banking, RunBodies.FromPlan("Regression 4.3", plan), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var run = ApiClient.Deserialize<TestRun>(response);
        Assert.Multiple(() =>
        {
            Assert.That(run.Key, Is.EqualTo("TR-1"));
            Assert.That(run.Status, Is.EqualTo(TestRunStatus.NOT_STARTED), "a run starts with its first recorded result");
            Assert.That(run.Source, Is.EqualTo(TestRunSource.MANUAL));
            Assert.That(run.CreatedBy?.Id, Is.EqualTo(people.Lead));
            Assert.That(run.CreatedBy?.DisplayName, Is.EqualTo("L. Lead of Acme"), "the company membership's name");
            Assert.That(run.StartedAt, Is.Null);
            Assert.That(run.CompletedAt, Is.Null);
            Assert.That(run.PlanKey, Is.EqualTo("TP-1"));
            Assert.That(ApiClient.Header(response, "Location"), Is.EqualTo($"/api/v1/projects/{people.Banking:D}/runs/{run.Id:D}"));
        });
    }

    [Test]
    public async Task TheRun_Should_StoreTheReleaseAndItsSortKey_When_AReleaseIsSent()
    {
        var body = RunBodies.OnCases("Regression 4.3.0", cases.CaseA).With("releaseVersion", "4.3.0").With("buildNumber", "4471");

        var run = await flow.RunAsync(lead, people.Banking, body);

        Assert.That(
            await RunRows.ColumnAsync(people.Acme, run.Id, "release_sort_key", Cancellation), Is.EqualTo("00004.00003.00000.1"));
    }

    [Test]
    public async Task TheRun_Should_SortRelease19Before110_When_BothAreCreated()
    {
        var nine = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("1.9", cases.CaseA).With("releaseVersion", "1.9"));
        var ten = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("1.10", cases.CaseA).With("releaseVersion", "1.10"));

        var nineKey = await RunRows.ColumnAsync(people.Acme, nine.Id, "release_sort_key", Cancellation);
        var tenKey = await RunRows.ColumnAsync(people.Acme, ten.Id, "release_sort_key", Cancellation);

        Assert.That(string.CompareOrdinal(nineKey, tenKey), Is.LessThan(0), $"'{nineKey}' must sort before '{tenKey}'");
    }

    [Test]
    public async Task TheRun_Should_UseTheReleaseAsItsOwnSortKey_When_ItIsNotSemver()
    {
        var body = RunBodies.OnCases("Nightly", cases.CaseA).With("releaseVersion", "nightly-2026-08-01");

        var run = await flow.RunAsync(lead, people.Banking, body);

        Assert.That(await RunRows.ColumnAsync(people.Acme, run.Id, "release_sort_key", Cancellation), Is.EqualTo("nightly-2026-08-01"));
    }

    [Test]
    public async Task TheRun_Should_HaveNoSortKey_When_ThereIsNoRelease()
    {
        var run = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Ad hoc", cases.CaseA));

        Assert.That(await RunRows.ColumnAsync(people.Acme, run.Id, "release_sort_key", Cancellation), Is.Null);
    }

    [Test]
    public async Task TheRun_Should_CopyTheReleaseOntoEveryExecution_When_AReleaseIsSent()
    {
        var body = RunBodies.OnCases("Regression 4.3.0", cases.CaseA, cases.CaseB).With("releaseVersion", "4.3.0");

        var run = await flow.RunAsync(lead, people.Banking, body);

        Assert.That(
            await RunRows.ExecutionReleasesAsync(people.Acme, run.Id, Cancellation),
            Is.EqualTo(new[] { "4.3.0|00004.00003.00000.1", "4.3.0|00004.00003.00000.1" }));
    }

    [Test]
    public async Task TheRun_Should_TakeTheDefaultConfiguration_When_NoneIsNamed()
    {
        var run = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Regression", cases.CaseA));

        Assert.Multiple(() =>
        {
            Assert.That(run.Configuration.Id, Is.EqualTo(world.DefaultConfiguration));
            Assert.That(run.Configuration.IsDefault, Is.True);
        });
    }

    [Test]
    public async Task TheRun_Should_AuditTheRunTheChecklistSizeAndThePlan_When_ItIsCreated()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);
        var mark = await PlanRows.AuditMarkAsync(people.Acme, Cancellation);

        await flow.RunAsync(lead, people.Banking, RunBodies.FromPlan("Regression", plan));

        var rows = await PlanRows.AuditSinceAsync(people.Acme, mark, Cancellation);
        Assert.That(rows.Select(row => row.Action), Is.EqualTo(new[] { "run.created" }));
        Assert.Multiple(() =>
        {
            Assert.That(rows[0].ChangeString("key"), Is.EqualTo("TR-1"));
            Assert.That(rows[0].Change("executions"), Is.EqualTo("2"));
            Assert.That(rows[0].Changes, Does.Contain(plan.ToString("D")));
        });
    }

    [Test]
    public async Task TheRun_Should_BeKeyedPerCompanyAndInvisibleToTheOther_When_BothCompaniesCreate()
    {
        var acme = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Acme's", cases.CaseA));
        var umbra = await flow.RunAsync(outsider, people.UmbraBanking, RunBodies.OnCases("Umbra's", cases.UmbraCase));

        var foreign = await Api.Runs(outsider).GetRawAsync(people.Banking, acme.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(acme.Key, Is.EqualTo("TR-1"));
            Assert.That(umbra.Key, Is.EqualTo("TR-1"));
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), foreign.Content);
        });
    }

    [Test]
    public async Task Git_Should_ServeTheCommitAndBranch_When_BothAreSent()
    {
        var body = RunBodies.OnCases("Regression 4.3.0", cases.CaseA).With("commitSha", "4f9c2b1e8a7d").With("branch", "release/4.3");

        var run = await flow.RunAsync(lead, people.Banking, body);

        Assert.Multiple(() =>
        {
            Assert.That(run.CommitSha, Is.EqualTo("4f9c2b1e8a7d"));
            Assert.That(run.Branch, Is.EqualTo("release/4.3"));
        });
    }

    [Test]
    public async Task Git_Should_WriteTheTrimmedValuesToTheRow_When_TheyArePastedWithSpaces()
    {
        var body = RunBodies.OnCases("Regression 4.3.0", cases.CaseA)
            .With("commitSha", "  4f9c2b1e8a7d  ")
            .With("branch", "  release/4.3  ");

        var run = await flow.RunAsync(lead, people.Banking, body);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await RunRows.ColumnAsync(people.Acme, run.Id, "commit_sha", Cancellation), Is.EqualTo("4f9c2b1e8a7d"));
            Assert.That(await RunRows.ColumnAsync(people.Acme, run.Id, "branch", Cancellation), Is.EqualTo("release/4.3"));
        });
    }

    [Test]
    public async Task Git_Should_PreserveTheCase_When_TheShaIsUpperCase()
    {
        var run = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Regression", cases.CaseA).With("commitSha", "4F9C2B1"));

        Assert.That(await RunRows.ColumnAsync(people.Acme, run.Id, "commit_sha", Cancellation), Is.EqualTo("4F9C2B1"));
    }

    [Test]
    public async Task Git_Should_ServeNullForBoth_When_NeitherIsSent()
    {
        var response = await Api.Runs(lead).CreateRawAsync(people.Banking, RunBodies.OnCases("Ad hoc", cases.CaseA), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(
            new ServedJson(ApiClient.Body(response)).NullNames(),
            Is.SupersetOf(new[] { "commitSha", "branch" }),
            "present and null: the contract marks both required and nullable");
    }

    [Test]
    public async Task Git_Should_Answer400OnCommitSha_When_ABranchNameIsSentAsTheCommit()
    {
        var body = RunBodies.OnCases("Regression", cases.CaseA).With("commitSha", "release/4.3");

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(refused), Does.Not.Contain("branch"));
            Assert.That(ApiClient.FieldErrors(refused, "commitSha"), Has.Some.Contains("record it as the branch instead"));
            Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Git_Should_Answer400OnCommitSha_When_TheShaHasSixCharacters()
    {
        var body = RunBodies.OnCases("Six", cases.CaseA).With("commitSha", "4f9c2b");

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("commitSha"));
    }

    [Test]
    public async Task Git_Should_AcceptTheSha_When_ItHasSevenCharacters()
    {
        var body = RunBodies.OnCases("Seven", cases.CaseA).With("commitSha", "4f9c2b1");

        var created = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), created.Content);
    }

    [Test]
    public async Task Git_Should_AcceptAGeneratedBranchName_When_ItIsAPath()
    {
        var body = RunBodies.OnCases("Dependabot", cases.CaseA).With("branch", "dependabot/gradle/org.springframework.boot-3.5.6");

        var created = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), created.Content);
    }

    [Test]
    public async Task Git_Should_Answer400OnBranch_When_TheBranchIsTooLong()
    {
        var body = RunBodies.OnCases("Too long", cases.CaseA).With("branch", new string('b', 256));

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("branch"));
    }

    [Test]
    public async Task Validation_Should_Answer400OnPlanIdAndWriteNothing_When_ThePlanScopeIsEmpty()
    {
        var empty = await new PlanFlow(Api, Cancellation).PlanAsync(lead, people.Banking, "Not scoped yet");

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, RunBodies.FromPlan("Nothing to do", empty), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "an empty run renders as 100% complete: " + refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("planId"));
            Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Validation_Should_Answer400OnCaseIds_When_ThereIsNoScopeAtAll()
    {
        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, RunBodies.FromPlan("Nothing at all", null), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("caseIds"));
    }

    [Test]
    public async Task Validation_Should_Answer400OnName_When_TheNameIsBlank()
    {
        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, RunBodies.OnCases("   ", cases.CaseA), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("name"));
    }

    [Test]
    public async Task Validation_Should_Answer400OnName_When_TheNameHas201Characters()
    {
        var body = RunBodies.OnCases(new string('n', 201), cases.CaseA);

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("name"));
    }

    [Test]
    public async Task Validation_Should_Answer400OnPlanId_When_ThePlanIsASiblingProjects()
    {
        var mobilePlan = await new PlanFlow(Api, Cancellation).PlanAsync(lead, people.Mobile, "Mobile 1.0", [suites.Mobile]);

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, RunBodies.FromPlan("Wrong plan", mobilePlan), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("planId"));
    }

    [Test]
    public async Task Validation_Should_Answer400OnCaseIds_When_TheCaseIsASiblingProjects()
    {
        var body = RunBodies.OnCases("Wrong case", cases.MobileCase);

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("caseIds"));
            Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Validation_Should_Answer400OnConfigurationId_When_TheConfigurationIsASiblingProjects()
    {
        var body = RunBodies.OnCases("Wrong environment", cases.CaseA).With("configurationId", world.MobileConfiguration);

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("configurationId"));
    }

    [Test]
    public async Task Validation_Should_Answer400OnAssigneeId_When_TheAssigneeIsNoMember()
    {
        var body = RunBodies.OnCases("Assigned to nobody here", cases.CaseA).With("assigneeId", people.Outsider);

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("assigneeId"));
    }

    [Test]
    public async Task Validation_Should_BurnNoKey_When_CreatesAreRefused()
    {
        var first = await Api.Runs(lead).CreateRawAsync(people.Banking, RunBodies.OnCases(string.Empty, cases.CaseA), null, Cancellation);
        var second = await Api.Runs(lead).CreateRawAsync(people.Banking, RunBodies.OnCases(string.Empty, cases.CaseA), null, Cancellation);

        var run = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Finally", cases.CaseA));

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), first.Content);
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), second.Content);
            Assert.That(run.Key, Is.EqualTo("TR-1"));
        });
    }

    [Test]
    public async Task Idempotency_Should_Replay200AndWriteOneChecklist_When_TheSameKeyIsSentTwice()
    {
        var body = RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB);
        var first = await Api.Runs(lead).CreateAsync(people.Banking, body, "intent-1", HttpStatusCode.Created, Cancellation);

        var second = await Api.Runs(lead).CreateRawAsync(people.Banking, body, "intent-1", Cancellation);

        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK), second.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Deserialize<TestRun>(second).Id, Is.EqualTo(first.Id));
            Assert.That(ApiClient.Header(second, "Location"), Is.Null);
            Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.EqualTo(1));
            Assert.That(await RunRows.ExecutionCountAsync(people.Acme, Cancellation), Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Idempotency_Should_AnswerTheOriginalRun_When_TheRetriedBodyHasDrifted()
    {
        var first = await Api.Runs(lead).CreateAsync(
            people.Banking, RunBodies.OnCases("Regression", cases.CaseA), "intent-2", HttpStatusCode.Created, Cancellation);

        var retry = await Api.Runs(lead).CreateAsync(
            people.Banking, RunBodies.OnCases(string.Empty, cases.CaseA), "intent-2", HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(retry.Name, Is.EqualTo("Regression"));
            Assert.That(retry.Id, Is.EqualTo(first.Id));
        });
    }

    [Test]
    public async Task Idempotency_Should_MakeARunEach_When_TheKeysDifferOrAreAbsent()
    {
        var runs = Api.Runs(lead);
        await runs.CreateAsync(
            people.Banking, RunBodies.OnCases("A", cases.CaseA, cases.CaseB), "intent-a", HttpStatusCode.Created, Cancellation);
        await runs.CreateAsync(
            people.Banking, RunBodies.OnCases("B", cases.CaseA, cases.CaseB), "intent-b", HttpStatusCode.Created, Cancellation);

        await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("C", cases.CaseA, cases.CaseB));

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.EqualTo(3));
            Assert.That(await RunRows.ExecutionCountAsync(people.Acme, Cancellation), Is.EqualTo(6));
        });
    }

    [Test]
    public async Task Idempotency_Should_Answer400OnTheHeader_When_TheKeyHas201Characters()
    {
        var body = RunBodies.OnCases("Regression", cases.CaseA);

        var refused = await Api.Runs(lead).CreateRawAsync(people.Banking, body, new string('k', 201), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("Idempotency-Key"));
            Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Gating_Should_Answer409NamingTheCasesAndWriteNothing_When_TheyAreDrafts()
    {
        await flow.GateAsync(lead, people.Banking, true);

        var refused = await Api.Runs(engineer).CreateRawAsync(
            people.Banking, RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        var detail = ApiClient.Deserialize<Problem>(refused).Detail;
        var first = await CaseWrites.ColumnOfAsync(people.Acme, cases.CaseA, "key", Cancellation);
        var second = await CaseWrites.ColumnOfAsync(people.Acme, cases.CaseB, "key", Cancellation);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(detail, Does.Contain("only runs approved test cases"));
            Assert.That(detail, Does.Contain("2 of the 2"));
            Assert.That(detail, Does.Contain(first!));
            Assert.That(detail, Does.Contain(second!));
            Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.Zero);
            Assert.That(await RunRows.ExecutionCountAsync(people.Acme, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Gating_Should_NameTheBlockedPlan_Only_WhileTheGateIsOnAndItsCasesAreUnapproved()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);
        var whileOff = await Api.Projects(lead).ReviewImpactAsync(people.Banking, Cancellation);

        await flow.GateAsync(lead, people.Banking, true);
        var whileOn = await Api.Projects(lead).ReviewImpactAsync(people.Banking, Cancellation);
        await flow.ApproveAsync(lead, people.Banking, cases.CaseA, cases.CaseB);
        var onceApproved = await Api.Projects(lead).ReviewImpactAsync(people.Banking, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(whileOff.PlansBlockedFromRunning, Is.Empty, "with the gate off no run is refused for this reason");
            Assert.That(whileOn.PlansBlockedFromRunning.Select(blocked => blocked.PlanId), Is.EqualTo(new[] { plan }));
            Assert.That(onceApproved.PlansBlockedFromRunning, Is.Empty, "the predicate is over the resolved set");
        });
    }

    [Test]
    public async Task Gating_Should_CreateTheRun_When_EveryCaseIsApproved()
    {
        await flow.ApproveAsync(lead, people.Banking, cases.CaseA, cases.CaseB);
        await flow.GateAsync(lead, people.Banking, true);

        var run = await flow.RunAsync(engineer, people.Banking, RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB));

        Assert.That(
            await RunRows.CaseIdsOfAsync(people.Acme, run.Id, Cancellation), Is.EquivalentTo(new[] { cases.CaseA, cases.CaseB }));
    }

    [Test]
    public async Task Gating_Should_Answer409_When_ARunFromAPlanResolvesToDrafts()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);
        await flow.GateAsync(lead, people.Banking, true);

        var refused = await Api.Runs(engineer).CreateRawAsync(people.Banking, RunBodies.FromPlan("Regression", plan), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), "naming the plan must not bypass the gate: " + refused.Content);
        Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.Zero);
    }

    [Test]
    public async Task Gating_Should_Answer409_When_ATagOrASuiteResolvesToDrafts()
    {
        await flow.GateAsync(lead, people.Banking, true);

        var byTag = await Api.Runs(engineer).CreateRawAsync(
            people.Banking, RunBodies.OnScope("By tag", [], [], ["refunds"]), null, Cancellation);
        var bySuite = await Api.Runs(engineer).CreateRawAsync(
            people.Banking, RunBodies.OnScope("By suite", [], [suites.Payments], []), null, Cancellation);

        Assert.That(byTag.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), byTag.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(bySuite.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), bySuite.Content);
            Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Gating_Should_RefuseTheWholeRun_When_OneCaseIsUnapproved()
    {
        await flow.ApproveAsync(lead, people.Banking, cases.CaseA);
        await flow.GateAsync(lead, people.Banking, true);

        var refused = await Api.Runs(engineer).CreateRawAsync(
            people.Banking, RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        var detail = ApiClient.Deserialize<Problem>(refused).Detail;
        var approved = await CaseWrites.ColumnOfAsync(people.Acme, cases.CaseA, "key", Cancellation);
        var unapproved = await CaseWrites.ColumnOfAsync(people.Acme, cases.CaseB, "key", Cancellation);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(detail, Does.Contain("1 of the 2"));
            Assert.That(detail, Does.Contain(unapproved!));
            Assert.That(detail, Does.Not.Contain(approved!));
            Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Gating_Should_CreateTheRunAndAuditTheOverride_When_ALeadOverrides()
    {
        await flow.GateAsync(lead, people.Banking, true);
        var mark = await PlanRows.AuditMarkAsync(people.Acme, Cancellation);
        var body = RunBodies.OnCases("Hotfix at 2am", cases.CaseA, cases.CaseB).With("overrideApprovalGate", true);

        await flow.RunAsync(lead, people.Banking, body);

        var rows = await PlanRows.AuditSinceAsync(people.Acme, mark, Cancellation);
        var created = rows.Single(row => row.Action == "run.created");
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await RunRows.ExecutionCountAsync(people.Acme, Cancellation), Is.EqualTo(2));
            Assert.That(created.Change("approvalGateOverridden"), Is.EqualTo("true"), "this row is the documented override");
            Assert.That(
                await CaseWrites.ColumnOfAsync(people.Acme, cases.CaseA, "lifecycle_status", Cancellation),
                Is.EqualTo("DRAFT"),
                "the cases are left honestly unapproved");
        });
    }

    [Test]
    public async Task Gating_Should_Answer409_When_AnEngineerAsksToOverride()
    {
        await flow.GateAsync(lead, people.Banking, true);
        var body = RunBodies.OnCases("Hotfix", cases.CaseA).With("overrideApprovalGate", true);

        var refused = await Api.Runs(engineer).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), "the flag grants nothing: " + refused.Content);
        Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.Zero);
    }

    [Test]
    public async Task Gating_Should_AuditNoOverride_When_TheProjectIsNotGated()
    {
        var mark = await PlanRows.AuditMarkAsync(people.Acme, Cancellation);
        var body = RunBodies.OnCases("Regression", cases.CaseA).With("overrideApprovalGate", true);

        await flow.RunAsync(lead, people.Banking, body);

        var rows = await PlanRows.AuditSinceAsync(people.Acme, mark, Cancellation);
        Assert.That(rows.Single(row => row.Action == "run.created").Changes, Does.Not.Contain("approvalGateOverridden"));
    }

    [Test]
    public async Task Gating_Should_ReportTheFieldError_When_ABadPayloadIsAlsoGated()
    {
        await flow.GateAsync(lead, people.Banking, true);
        var body = RunBodies.OnCases("Regression", cases.CaseA, cases.UmbraCase);

        var refused = await Api.Runs(engineer).CreateRawAsync(people.Banking, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("caseIds"));
    }

    [Test]
    public async Task Gating_Should_Answer409_When_PeerSignOffIsSwitchedOff()
    {
        await flow.GateAsync(lead, people.Banking, true);
        var settings = await Api.Projects(lead).SettingsAsync(people.Banking, Cancellation);

        var refused = await Api.Runs(engineer).CreateRawAsync(
            people.Banking, RunBodies.OnCases("Regression", cases.CaseA), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(settings.ReviewEnabledCase, Is.False, "the fixture must be in the state this test is about");
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        });
    }

    [Test]
    public async Task Gating_Should_CreateTheRun_When_OnlyASiblingProjectIsGated()
    {
        await flow.GateAsync(lead, people.Mobile, true);

        var created = await Api.Runs(engineer).CreateRawAsync(
            people.Banking, RunBodies.OnCases("Regression", cases.CaseA), null, Cancellation);

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), created.Content);
    }
}
