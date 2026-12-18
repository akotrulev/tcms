using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// <c>POST /projects/{projectId}/runs/{runId}/clone</c>: the same cases, none of the answers. Ported from
/// <c>backend/src/test/java/com/tcms/execution/RunCloneEndpointTest.java</c>, one .NET group of tests per Java nested class
/// (<c>RecordedScope_</c>, <c>Gate_</c>, <c>Copying_</c>, <c>Gating_</c>).
/// </summary>
/// <remarks>
/// What the Java class caught: a clone that brings the results with it, an inherited approval override, a clone that re-resolves
/// the scope, and an assignee invented out of a heterogeneous checklist. Each test seeds two fresh companies, the reset the Java
/// made between tests, and every source run is created through <c>POST /runs</c>. Added: the anonymous <c>401</c>.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class RunCloneEndpointTests : BothBackendsTest
{
    private RunWorld world = null!;
    private PlanWorld people = null!;
    private PlanSuites suites = null!;
    private RunCases cases = null!;
    private RunFlow flow = null!;
    private string lead = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;
    private string robot = string.Empty;

    [SetUp]
    public async Task SeedTheProjects()
    {
        world = await new RunSeeder(Seed, RunRows).SeedAsync("RCL", Cancellation);
        people = world.People;
        suites = world.Suites;
        lead = await IssuedSessionAsync(people.Lead, people.Acme);
        viewer = await IssuedSessionAsync(people.Viewer, people.Acme);
        noGrant = await IssuedSessionAsync(people.NoGrant, people.Acme);
        robot = await IssuedSessionAsync(world.Robot, people.Acme);
        var outsider = await IssuedSessionAsync(people.Outsider, people.Umbra);
        flow = new RunFlow(Api, Seed, Cancellation);
        cases = await flow.CasesAsync(world, lead, outsider);
    }

    [Test]
    public async Task RecordedScope_Should_RecordTheArmsAsked_When_TheRunIsCreated()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnScope("Smoke", [], [suites.Payments], ["refunds"]));

        var scope = (await Api.Runs(lead).GetAsync(people.Banking, source.Id, HttpStatusCode.OK, Cancellation)).ScopeRequest;

        Assert.That(scope, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(scope!.SuiteIds, Has.Count.EqualTo(1));
            Assert.That(scope.Tags, Has.Count.EqualTo(1));
            Assert.That(scope.CaseIds, Is.Empty, "the request named no case; the resolved set is the checklist");
        });
    }

    [Test]
    public async Task RecordedScope_Should_RecordThePlanOrNull_When_TheRunIsPlanScopedOrAdHoc()
    {
        var plan = await flow.ReleasePlanAsync(lead, world, cases);
        var fromPlan = await flow.RunAsync(lead, people.Banking, RunBodies.FromPlan("From the plan", plan));
        var adHoc = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Ad hoc", cases.CaseA));

        var planned = await Api.Runs(lead).GetAsync(people.Banking, fromPlan.Id, HttpStatusCode.OK, Cancellation);
        var unplanned = await Api.Runs(lead).GetAsync(people.Banking, adHoc.Id, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(planned.ScopeRequest?.PlanId, Is.EqualTo(plan));
            Assert.That(unplanned.ScopeRequest, Is.Not.Null);
            Assert.That(unplanned.ScopeRequest?.PlanId, Is.Null);
        });
    }

    [Test]
    public async Task RecordedScope_Should_ReResolveTheArms_When_TheCloneAsksToRescope()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnScope("Smoke", [], [], ["refunds"]));
        var sourceCount = await RunRows.ExecutionCountOfAsync(people.Acme, source.Id, Cancellation);
        await Seed.CaseTagAsync(people.Acme, cases.CaseB, "refunds", Cancellation);

        var plain = await Api.Runs(lead).CloneAsync(
            people.Banking, source.Id, RunBodies.Named("As it was"), null, HttpStatusCode.Created, Cancellation);
        var rescoped = await Api.Runs(lead).CloneAsync(
            people.Banking, source.Id, RunBodies.Named("The suite again").With("rescope", true), null, HttpStatusCode.Created, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(sourceCount, Is.EqualTo(1));
            Assert.That(await RunRows.ExecutionCountOfAsync(people.Acme, plain.Id, Cancellation), Is.EqualTo(1));
            Assert.That(await RunRows.ExecutionCountOfAsync(people.Acme, rescoped.Id, Cancellation), Is.EqualTo(2));
        });
    }

    [Test]
    public async Task RecordedScope_Should_Answer400OnRescope_When_TheSourceRecordedNoRequest()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Regression", cases.CaseA));
        await Seed.ClearRunScopeAsync(people.Acme, source.Id, Cancellation);

        var refused = await Api.Runs(lead).CloneRawAsync(
            people.Banking, source.Id, RunBodies.Named("Again").With("rescope", true), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "never downgraded to a plain clone: " + refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("rescope"));
    }

    [Test]
    public async Task RecordedScope_Should_ReRunTheMaterialisedList_When_TheCloneDoesNotAsk()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnScope("Smoke", [], [], ["refunds"]));
        await Seed.CaseTagAsync(people.Acme, cases.CaseB, "refunds", Cancellation);

        var clone = await Api.Runs(lead).CloneAsync(
            people.Banking, source.Id, RunBodies.Named("Copy"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(await RunRows.ExecutionCountOfAsync(people.Acme, clone.Id, Cancellation), Is.EqualTo(1));
    }

    [Test]
    public async Task Gate_Should_Answer403_When_AViewerClones()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB));

        var refused = await Api.Runs(viewer).CloneRawAsync(people.Banking, source.Id, RunBodies.Named("Copy"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
    }

    [Test]
    public async Task Gate_Should_Answer201_When_AnAutomationServiceClones()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB));

        var created = await Api.Runs(robot).CloneRawAsync(
            people.Banking, source.Id, RunBodies.Named("Nightly again"), null, Cancellation);

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), "it may open a run, and a clone is a run: " + created.Content);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_AMemberWithNoGrantClones()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB));

        var refused = await Api.Runs(noGrant).CloneRawAsync(people.Banking, source.Id, RunBodies.Named("Copy"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "never 403: " + refused.Content);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheRunIsNamedThroughASiblingProject()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB));

        var refused = await Api.Runs(lead).CloneRawAsync(people.Mobile, source.Id, RunBodies.Named("Copy"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the second path segment is gated too: " + refused.Content);
    }

    [Test]
    public async Task Gate_Should_Answer401_When_ACloneCarriesNoToken()
    {
        var refused = await Api.Runs(string.Empty).CloneRawAsync(
            people.Banking, Ids.NewId(), RunBodies.Named("Copy"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Copying_Should_GiveTheSameCasesAndNoneOfTheAnswers_When_ARunIsCloned()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB));

        var copy = await Api.Runs(lead).CloneAsync(
            people.Banking, source.Id, RunBodies.Named("Regression, build 42"), null, HttpStatusCode.Created, Cancellation);

        var covered = await RunRows.CaseIdsOfAsync(people.Acme, source.Id, Cancellation);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(covered, Is.EquivalentTo(new[] { cases.CaseA, cases.CaseB }));
            Assert.That(await RunRows.CaseIdsOfAsync(people.Acme, copy.Id, Cancellation), Is.EqualTo(covered));
            Assert.That(await RunRows.RecordedCountAsync(people.Acme, copy.Id, Cancellation), Is.Zero, "a clone starts untested");
            Assert.That(copy.Key, Is.Not.EqualTo(source.Key));
        });
    }

    [Test]
    public async Task Copying_Should_TakeTheNewBuildNumberAndKeepTheRelease_When_OnlyTheBuildIsOverridden()
    {
        var body = RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB).With("releaseVersion", "4.3.0").With("buildNumber", "41");
        var source = await flow.RunAsync(lead, people.Banking, body);

        var copy = await Api.Runs(lead).CloneAsync(
            people.Banking,
            source.Id,
            RunBodies.Named("Regression, build 42").With("buildNumber", "42"),
            null,
            HttpStatusCode.Created,
            Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(copy.BuildNumber, Is.EqualTo("42"));
            Assert.That(copy.ReleaseVersion, Is.EqualTo("4.3.0"), "omitted means the source's");
        });
    }

    [Test]
    public async Task Copying_Should_NotInheritTheCommitAndBranch_When_ARunIsCloned()
    {
        var body = RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB)
            .With("releaseVersion", "4.3.0")
            .With("commitSha", "4f9c2b1e8a7d")
            .With("branch", "release/4.3");
        var source = await flow.RunAsync(lead, people.Banking, body);

        var copy = await Api.Runs(lead).CloneAsync(
            people.Banking, source.Id, RunBodies.Named("Re-run"), null, HttpStatusCode.Created, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(copy.CommitSha, Is.Null);
            Assert.That(copy.Branch, Is.Null);
            Assert.That(await RunRows.ColumnAsync(people.Acme, copy.Id, "commit_sha", Cancellation), Is.Null, "in the row too");
            Assert.That(
                await RunRows.ColumnAsync(people.Acme, source.Id, "commit_sha", Cancellation),
                Is.EqualTo("4f9c2b1e8a7d"),
                "the source keeps its own: a clone is not a move");
        });
    }

    [Test]
    public async Task Copying_Should_CarryTheResolvedCasesAndNotTheArms_When_TheSourceWasSuiteScoped()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnScope("By folder", [], [suites.Refunds], []));
        var later = await new PlanFlow(Api, Cancellation).CaseAsync(lead, people.Banking, suites.Refunds, "Authored after the run");

        var copy = await Api.Runs(lead).CloneAsync(
            people.Banking, source.Id, RunBodies.Named("Same folder, later"), null, HttpStatusCode.Created, Cancellation);

        var copied = await RunRows.CaseIdsOfAsync(people.Acme, copy.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(copied, Is.EqualTo(new[] { cases.CaseA }));
            Assert.That(copied, Does.Not.Contain(later));
        });
    }

    [Test]
    public async Task Copying_Should_LeaveTheChecklistUnassigned_When_NoAssigneeIsSent()
    {
        var body = RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB).With("assigneeId", people.Engineer);
        var source = await flow.RunAsync(lead, people.Banking, body);
        var sourceAssigned = await RunRows.AssignedCountAsync(people.Acme, source.Id, Cancellation);

        var copy = await Api.Runs(lead).CloneAsync(
            people.Banking, source.Id, RunBodies.Named("Unowned copy"), null, HttpStatusCode.Created, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(sourceAssigned, Is.EqualTo(2));
            Assert.That(await RunRows.AssignedCountAsync(people.Acme, copy.Id, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Copying_Should_Answer400AndWriteNothing_When_TheNameIsBlank()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB));

        var refused = await Api.Runs(lead).CloneRawAsync(people.Banking, source.Id, RunBodies.Named("  "), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(await RunRows.RunCountAsync(people.Acme, Cancellation), Is.EqualTo(1));
    }

    [Test]
    public async Task Copying_Should_CloneOnce_When_TheSameKeyIsRetried()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB));

        var first = await Api.Runs(lead).CloneRawAsync(people.Banking, source.Id, RunBodies.Named("Build 42"), "ri-1", Cancellation);
        var second = await Api.Runs(lead).CloneRawAsync(people.Banking, source.Id, RunBodies.Named("Build 42"), "ri-1", Cancellation);

        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK), second.Content);
            Assert.That(await RunRows.ExecutionCountAsync(people.Acme, Cancellation), Is.EqualTo(4), "no second checklist");
        });
    }

    [Test]
    public async Task Copying_Should_AuditBothKeysBesideTheCreatedRow_When_ARunIsCloned()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB));
        var mark = await PlanRows.AuditMarkAsync(people.Acme, Cancellation);

        var copy = await Api.Runs(lead).CloneAsync(
            people.Banking, source.Id, RunBodies.Named("Build 42"), null, HttpStatusCode.Created, Cancellation);

        var rows = await PlanRows.AuditSinceAsync(people.Acme, mark, Cancellation);
        Assert.That(rows.Select(row => row.Action), Is.EquivalentTo(new[] { "run.created", "run.cloned" }));
        var cloned = rows.Single(row => row.Action == "run.cloned");
        Assert.Multiple(() =>
        {
            Assert.That(cloned.Changes, Does.Contain(source.Key));
            Assert.That(cloned.Changes, Does.Contain(copy.Key));
        });
    }

    [Test]
    public async Task Gating_Should_Answer409_When_TheSourceWasCreatedWithAnOverride()
    {
        await flow.GateAsync(lead, people.Banking, true);
        var body = RunBodies.OnCases("Hotfix at 2am", cases.CaseA, cases.CaseB).With("overrideApprovalGate", true);
        var source = await flow.RunAsync(lead, people.Banking, body);

        var refused = await Api.Runs(lead).CloneRawAsync(people.Banking, source.Id, RunBodies.Named("Hotfix again"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), "the override is not inherited: " + refused.Content);
        Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("only runs approved test cases"));
    }

    [Test]
    public async Task Gating_Should_Clone_When_TheCallerOverridesAgain()
    {
        await flow.GateAsync(lead, people.Banking, true);
        var body = RunBodies.OnCases("Hotfix at 2am", cases.CaseA, cases.CaseB).With("overrideApprovalGate", true);
        var source = await flow.RunAsync(lead, people.Banking, body);

        var created = await Api.Runs(lead).CloneRawAsync(
            people.Banking, source.Id, RunBodies.Named("Hotfix again").With("overrideApprovalGate", true), null, Cancellation);

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), created.Content);
    }

    [Test]
    public async Task Gating_Should_Answer409_When_TheProjectIsGatedAfterTheSourceRan()
    {
        var source = await flow.RunAsync(lead, people.Banking, RunBodies.OnCases("Regression", cases.CaseA, cases.CaseB));
        await flow.GateAsync(lead, people.Banking, true);

        var refused = await Api.Runs(lead).CloneRawAsync(people.Banking, source.Id, RunBodies.Named("Copy"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), "a clone answers to today's policy: " + refused.Content);
    }
}
