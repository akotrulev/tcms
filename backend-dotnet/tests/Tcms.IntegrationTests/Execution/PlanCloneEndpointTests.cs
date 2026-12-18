using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// <c>POST /projects/{projectId}/plans/{planId}/clone</c>. Ported from
/// <c>backend/src/test/java/com/tcms/execution/PlanCloneEndpointTest.java</c>, one .NET group of tests per Java nested class
/// (<c>Gate_</c>, <c>Copying_</c>, <c>Trail_</c>).
/// </summary>
/// <remarks>
/// What the Java class caught: a clone routed through the create endpoint, which carried six of a plan's twelve fields; a
/// clone born at version 2; a clone of an approved plan that is itself approved; a retired metric making a plan uncloneable;
/// and the gate widening by accident. Each test seeds two fresh companies, the reset the Java made between tests. Differs from
/// the Java class: the catalogue check clones first, so it is not satisfied by a server with no clone endpoint. Added: the
/// anonymous <c>401</c>.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class PlanCloneEndpointTests : BothBackendsTest
{
    private PlanWorld world = null!;
    private PlanSuites suites = null!;
    private PlanFlow flow = null!;
    private Guid caseA;
    private Guid caseB;
    private Guid source;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;

    [SetUp]
    public async Task SeedTheFullPlan()
    {
        var seeder = new PlanSeeder(Seed);
        world = await seeder.SeedAsync("PCL", Cancellation);
        suites = await seeder.SuitesAsync(world, Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        engineer = await IssuedSessionAsync(world.Engineer, world.Acme);
        viewer = await IssuedSessionAsync(world.Viewer, world.Acme);
        noGrant = await IssuedSessionAsync(world.NoGrant, world.Acme);
        flow = new PlanFlow(Api, Cancellation);
        caseA = await flow.CaseAsync(lead, world.Banking, suites.Refunds, "Refund the whole captured amount");
        caseB = await flow.CaseAsync(lead, world.Banking, suites.Spare, "Partial refund rounds correctly");
    }

    [Test]
    public async Task Gate_Should_Answer403_When_AViewerClones()
    {
        source = await flow.FullPlanAsync(lead, world.Banking, suites.Refunds, caseA, caseB);

        var refused = await Api.Plans(viewer).CloneRawAsync(world.Banking, source, PlanBodies.Named("Copy"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_AMemberWithNoGrantClones()
    {
        source = await flow.FullPlanAsync(lead, world.Banking, suites.Refunds, caseA, caseB);

        var refused = await Api.Plans(noGrant).CloneRawAsync(world.Banking, source, PlanBodies.Named("Copy"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "membership conveys nothing: " + refused.Content);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_ThePlanIsNamedThroughASiblingProject()
    {
        source = await flow.FullPlanAsync(lead, world.Banking, suites.Refunds, caseA, caseB);

        var refused = await Api.Plans(lead).CloneRawAsync(world.Mobile, source, PlanBodies.Named("Copy"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the second path segment is checked against the first: " + refused.Content);
    }

    [Test]
    public async Task Gate_Should_GiveNoUngrantedWrite_When_EveryPlanCreatorAlsoHoldsPlanEdit()
    {
        source = await flow.FullPlanAsync(lead, world.Banking, suites.Refunds, caseA, caseB);

        var copy = await Api.Plans(engineer).CloneAsync(world.Banking, source, PlanBodies.Named("Copy"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(copy.ExitCriteria, Has.Count.EqualTo(1), "the clone writes criteria under plan:create alone");
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await PlanRows.RolesCreatingPlansAsync(world.Acme, Cancellation), Is.GreaterThan(0L));
            Assert.That(await PlanRows.RolesCreatingPlansWithoutEditingAsync(world.Acme, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Gate_Should_Answer401_When_ACloneCarriesNoToken()
    {
        var refused = await Api.Plans(string.Empty).CloneRawAsync(world.Banking, Ids.NewId(), PlanBodies.Named("Copy"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Copying_Should_CarryTheWholePlanAcross_When_ItIsCloned()
    {
        source = await flow.FullPlanAsync(lead, world.Banking, suites.Refunds, caseA, caseB);

        var copy = await Api.Plans(lead).CloneAsync(world.Banking, source, PlanBodies.Named("Release 4.4"), null, HttpStatusCode.Created, Cancellation);
        var detail = await Api.Plans(lead).GetAsync(world.Banking, copy.Id, Cancellation);

        Assert.That(detail.Sections.Select(section => section.Name), Is.EqualTo(new[] { "Payments", "Not started" }), "an empty section survives too");
        Assert.Multiple(() =>
        {
            Assert.That(detail.Name, Is.EqualTo("Release 4.4"));
            Assert.That(detail.Description, Is.EqualTo("Everything shipping in 4.3."));
            Assert.That(detail.MilestoneName, Is.EqualTo("4.3"));
            Assert.That(detail.SuiteIds, Is.EqualTo(new[] { suites.Refunds }));
            Assert.That(detail.CaseIds, Is.EqualTo(new[] { caseA }));
            Assert.That(detail.Tags, Is.EqualTo(new[] { "regression" }));
            Assert.That(detail.ScopeText, Is.EqualTo("The refund paths."));
            Assert.That(detail.OutOfScopeText, Is.EqualTo("Anything behind the flag."));
            Assert.That(detail.EntryCriteria, Has.Count.EqualTo(1));
            Assert.That(detail.ExitCriteria, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Copying_Should_CopyTheCriteriaColumnsAsStored_When_ItIsCloned()
    {
        source = await flow.FullPlanAsync(lead, world.Banking, suites.Refunds, caseA, caseB);

        var copy = await Api.Plans(lead).CloneAsync(world.Banking, source, PlanBodies.Named("Release 4.4"), null, HttpStatusCode.Created, Cancellation);

        var stored = await PlanRows.CriteriaAsync(world.Acme, source, Cancellation);
        Assert.That(await PlanRows.CriteriaAsync(world.Acme, copy.Id, Cancellation), Is.EqualTo(stored), "re-validating would strand a retired metric");
    }

    [Test]
    public async Task Copying_Should_GiveTheCloneExactlyOneVersion_When_ItIsCloned()
    {
        source = await flow.FullPlanAsync(lead, world.Banking, suites.Refunds, caseA, caseB);

        var copy = await Api.Plans(lead).CloneAsync(world.Banking, source, PlanBodies.Named("Release 4.4"), null, HttpStatusCode.Created, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await PlanRows.VersionNumbersAsync(world.Acme, copy.Id, Cancellation), Is.EqualTo(new[] { 1 }));
            Assert.That(copy.CurrentVersionNo, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Copying_Should_MakeADraft_When_TheSourceIsApproved()
    {
        source = await flow.FullPlanAsync(lead, world.Banking, suites.Refunds, caseA, caseB);
        await Seed.PlanStatusAsync(world.Acme, source, "APPROVED", Cancellation);

        var copy = await Api.Plans(lead).CloneAsync(world.Banking, source, PlanBodies.Named("Release 4.4"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(copy.Status, Is.EqualTo(TestPlanSummaryStatus.DRAFT), "a sign-off is never copied");
    }

    [Test]
    public async Task Copying_Should_GiveANewKeyAndLeaveTheSourceAlone_When_ItIsCloned()
    {
        source = await flow.FullPlanAsync(lead, world.Banking, suites.Refunds, caseA, caseB);
        var before = await Api.Plans(lead).GetRawAsync(world.Banking, source, Cancellation);

        var copy = await Api.Plans(lead).CloneAsync(world.Banking, source, PlanBodies.Named("Release 4.4"), null, HttpStatusCode.Created, Cancellation);
        var after = await Api.Plans(lead).GetRawAsync(world.Banking, source, Cancellation);

        Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.OK), before.Content);
        Assert.Multiple(() =>
        {
            Assert.That(copy.Key, Is.Not.EqualTo(ApiClient.Deserialize<TestPlan>(before).Key));
            Assert.That(ApiClient.Body(after), Is.EqualTo(ApiClient.Body(before)));
        });
    }

    [Test]
    public async Task Copying_Should_Answer400OnNameAndWriteNothing_When_TheNameIsBlank()
    {
        source = await flow.FullPlanAsync(lead, world.Banking, suites.Refunds, caseA, caseB);
        var before = await PlanRows.CountAsync(world.Acme, Cancellation);

        var refused = await Api.Plans(lead).CloneRawAsync(world.Banking, source, PlanBodies.Named("  "), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("name"));
        Assert.That(await PlanRows.CountAsync(world.Acme, Cancellation), Is.EqualTo(before));
    }

    [Test]
    public async Task Trail_Should_CloneOnce_When_TheSameKeyIsRetried()
    {
        source = await flow.FullPlanAsync(lead, world.Banking, suites.Refunds, caseA, caseB);
        var before = await PlanRows.CountAsync(world.Acme, Cancellation);

        var first = await Api.Plans(lead).CloneAsync(world.Banking, source, PlanBodies.Named("Release 4.4"), "pi-1", HttpStatusCode.Created, Cancellation);
        var second = await Api.Plans(lead).CloneAsync(world.Banking, source, PlanBodies.Named("Release 4.4"), "pi-1", HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(second.Id, Is.EqualTo(first.Id));
            Assert.That(await PlanRows.CountAsync(world.Acme, Cancellation), Is.EqualTo(before + 1));
        });
    }

    [Test]
    public async Task Trail_Should_AuditBothKeysBesideTheCreatedRow_When_ItIsCloned()
    {
        source = await flow.FullPlanAsync(lead, world.Banking, suites.Refunds, caseA, caseB);
        var original = await Api.Plans(lead).GetAsync(world.Banking, source, Cancellation);
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);

        var copy = await Api.Plans(lead).CloneAsync(world.Banking, source, PlanBodies.Named("Release 4.4"), null, HttpStatusCode.Created, Cancellation);

        var rows = await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation);
        Assert.That(rows.Select(row => row.Action), Is.EquivalentTo(new[] { "plan.created", "plan.cloned" }));
        var cloned = rows.Single(row => row.Action == "plan.cloned");
        Assert.Multiple(() =>
        {
            Assert.That(cloned.Changes, Does.Contain(original.Key));
            Assert.That(cloned.Changes, Does.Contain(copy.Key));
        });
    }
}
