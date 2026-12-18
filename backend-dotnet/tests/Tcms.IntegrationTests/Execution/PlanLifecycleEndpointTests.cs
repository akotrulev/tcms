using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// <c>PUT …/plans/{planId}/status</c>, <c>DELETE …/plans/{planId}</c> and <c>PUT …/plans/{planId}/archive</c> over HTTP,
/// against real Postgres with RLS in force. Ported from
/// <c>backend/src/test/java/com/tcms/execution/PlanLifecycleEndpointTest.java</c>, one .NET group of tests per Java nested
/// class (<c>Gate_</c>, <c>Ladder_</c>, <c>Delete_</c>, <c>Archiving_</c>).
/// </summary>
/// <remarks>
/// What the Java class caught: a gate decided by the target instead of the edge (an engineer rescinding a lead's approval);
/// approval reachable without submission; a delete that orphans runs; an idempotent set that writes anyway; an archive that
/// changes the status or locks the plan. Runs are written past the API, as the Java wrote them. Each test seeds two fresh
/// companies, the reset the Java made between tests. Added to the Java class: the anonymous <c>401</c> of the three writes.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class PlanLifecycleEndpointTests : BothBackendsTest
{
    private PlanWorld world = null!;
    private PlanFlow flow = null!;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTheTwoCompanies()
    {
        world = await new PlanSeeder(Seed).SeedAsync("PL", Cancellation);
        flow = new PlanFlow(Api, Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        engineer = await IssuedSessionAsync(world.Engineer, world.Acme);
        viewer = await IssuedSessionAsync(world.Viewer, world.Acme);
        noGrant = await IssuedSessionAsync(world.NoGrant, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
    }

    [Test]
    public async Task Gate_Should_SubmitThePlan_When_ATestEngineerAsks()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");

        var moved = await flow.MoveAsync(engineer, world.Banking, plan, PlanStatusInputStatus.IN_REVIEW);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(moved.Status, Is.EqualTo(TestPlanSummaryStatus.IN_REVIEW));
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "status", Cancellation), Is.EqualTo("IN_REVIEW"));
        });
    }

    [Test]
    public async Task Gate_Should_Answer403AndWriteNothing_When_ATestEngineerApproves()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        await flow.MoveAsync(lead, world.Banking, plan, PlanStatusInputStatus.IN_REVIEW);
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);

        var refused = await flow.AttemptMoveAsync(engineer, world.Banking, plan, "APPROVED");

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Body(refused), Does.Not.Contain("plan:approve"));
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "status", Cancellation), Is.EqualTo("IN_REVIEW"));
            Assert.That(await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Gate_Should_Answer403_When_ATestEngineerRescindsAnApproval()
    {
        var plan = await flow.ApprovedPlanAsync(lead, world.Banking, "Release 4.3");

        var refused = await flow.AttemptMoveAsync(engineer, world.Banking, plan, "DRAFT");

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "leaving an approval is an approval act: " + refused.Content);
        Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "status", Cancellation), Is.EqualTo("APPROVED"));
    }

    [Test]
    public async Task Gate_Should_LetALeadRescind_When_ThePlanIsApproved()
    {
        var plan = await flow.ApprovedPlanAsync(lead, world.Banking, "Release 4.3");

        await flow.MoveAsync(lead, world.Banking, plan, PlanStatusInputStatus.DRAFT);

        Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "status", Cancellation), Is.EqualTo("DRAFT"));
    }

    [Test]
    public async Task Gate_Should_Answer403AndWriteNothing_When_AViewerWhoReadsThePlanMovesIt()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);
        var read = await Api.Plans(viewer).GetRawAsync(world.Banking, plan, Cancellation);

        var refused = await flow.AttemptMoveAsync(viewer, world.Banking, plan, "IN_REVIEW");

        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK), "without the read a 403 passes as well against a route that does not exist");
        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "status", Cancellation), Is.EqualTo("DRAFT"));
            Assert.That(await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Gate_Should_Answer403_When_AViewerSendsAStatusOutsideTheVocabulary()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");

        var refused = await flow.AttemptMoveAsync(viewer, world.Banking, plan, "SHIPPED");

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "gated before it is parsed: " + refused.Content);
    }

    [Test]
    public async Task Gate_Should_Answer400OnStatus_When_ALeadSendsAStatusOutsideTheVocabulary()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");

        var refused = await flow.AttemptMoveAsync(lead, world.Banking, plan, "SHIPPED");

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("status"));
        Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "status", Cancellation), Is.EqualTo("DRAFT"));
    }

    [Test]
    public async Task Gate_Should_Answer404_When_AMemberWithNoGrantMovesOrDeletes()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");

        var moved = await flow.AttemptMoveAsync(noGrant, world.Banking, plan, "IN_REVIEW");
        var deleted = await Api.Plans(noGrant).DeleteRawAsync(world.Banking, plan, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(moved.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), moved.Content);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), deleted.Content);
        });
    }

    [Test]
    public async Task Gate_Should_Answer404_When_ThePlanIsForeignAbsentOrASiblingProjects()
    {
        var mine = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var theirs = await flow.PlanAsync(lead, world.Mobile, "Mobile 1.0");

        var foreign = await flow.AttemptMoveAsync(outsider, world.Banking, mine, "IN_REVIEW");
        var absent = await flow.AttemptMoveAsync(lead, world.Banking, Ids.NewId(), "IN_REVIEW");
        var sibling = await flow.AttemptMoveAsync(lead, world.Banking, theirs, "IN_REVIEW");

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the other client");
            Assert.That(absent.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "an id naming nothing");
            Assert.That(sibling.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "only the second path predicate refuses this one");
            Assert.That(await PlanRows.ColumnAsync(world.Acme, theirs, "status", Cancellation), Is.EqualTo("DRAFT"));
        });
    }

    [Test]
    public async Task Gate_Should_Answer401_When_AStatusMoveCarriesNoToken()
    {
        var refused = await flow.AttemptMoveAsync(string.Empty, world.Banking, Ids.NewId(), "IN_REVIEW");

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Gate_Should_Answer401_When_ADeleteCarriesNoToken()
    {
        var refused = await Api.Plans(string.Empty).DeleteRawAsync(world.Banking, Ids.NewId(), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Gate_Should_Answer401_When_AnArchiveCarriesNoToken()
    {
        var refused = await Api.Plans(string.Empty).SetArchivedRawAsync(world.Banking, Ids.NewId(), PlanBodies.Archived(true), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Ladder_Should_WalkTheThreeStatesAndRefuseAnApprovedPlanStraightBack_When_Moved()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");

        await flow.MoveAsync(lead, world.Banking, plan, PlanStatusInputStatus.IN_REVIEW);
        await flow.MoveAsync(lead, world.Banking, plan, PlanStatusInputStatus.APPROVED);
        var back = await flow.AttemptMoveAsync(lead, world.Banking, plan, "IN_REVIEW");
        await flow.MoveAsync(lead, world.Banking, plan, PlanStatusInputStatus.DRAFT);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(back.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), "withdrawing lands on DRAFT only: " + back.Content);
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "status", Cancellation), Is.EqualTo("DRAFT"));
        });
    }

    [Test]
    public async Task Ladder_Should_Answer409NamingTheStep_When_ADraftIsApproved()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");

        var refused = await flow.AttemptMoveAsync(lead, world.Banking, plan, "APPROVED");

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("Submit it for review first."));
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "status", Cancellation), Is.EqualTo("DRAFT"));
        });
    }

    [Test]
    public async Task Ladder_Should_WriteNothing_When_ThePlanAlreadyHasTheStatus()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        await flow.MoveAsync(lead, world.Banking, plan, PlanStatusInputStatus.IN_REVIEW);
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);
        var updatedBefore = await PlanRows.ColumnAsync(world.Acme, plan, "updated_at", Cancellation);

        var again = await flow.MoveAsync(lead, world.Banking, plan, PlanStatusInputStatus.IN_REVIEW);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(again.Status, Is.EqualTo(TestPlanSummaryStatus.IN_REVIEW));
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "updated_at", Cancellation), Is.EqualTo(updatedBefore));
            Assert.That(await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Ladder_Should_AuditEveryMoveUnderItsOwnVerbNamingBothEnds_When_Moved()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);

        await flow.MoveAsync(lead, world.Banking, plan, PlanStatusInputStatus.IN_REVIEW);
        await flow.MoveAsync(lead, world.Banking, plan, PlanStatusInputStatus.APPROVED);
        await flow.MoveAsync(lead, world.Banking, plan, PlanStatusInputStatus.DRAFT);

        var rows = await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation);
        Assert.That(rows.Select(row => row.Action), Is.EqualTo(new[] { "plan.submitted", "plan.approved", "plan.withdrawn" }));
        Assert.Multiple(() =>
        {
            Assert.That(rows[2].ChangeString("from"), Is.EqualTo("APPROVED"));
            Assert.That(rows[2].ChangeString("to"), Is.EqualTo("DRAFT"));
            Assert.That(rows[2].ChangeString("key"), Does.StartWith("TP-"));
        });
    }

    [Test]
    public async Task Delete_Should_SoftDeleteAndAnswer404Afterwards_When_ATestLeadDeletesAnUnrunPlan()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);

        var deleted = await Api.Plans(lead).DeleteRawAsync(world.Banking, plan, Cancellation);
        var read = await Api.Plans(lead).GetRawAsync(world.Banking, plan, Cancellation);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "deleted_at", Cancellation), Is.Not.Null, "soft");
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), read.Content);
            Assert.That((await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation)).Select(row => row.Action), Does.Contain("plan.deleted"));
        });
    }

    [Test]
    public async Task Delete_Should_Answer204_When_ATestEngineerDeletesALeadsPlan()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        await flow.MoveAsync(engineer, world.Banking, plan, PlanStatusInputStatus.IN_REVIEW);

        var deleted = await Api.Plans(engineer).DeleteRawAsync(world.Banking, plan, Cancellation);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
        Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "deleted_at", Cancellation), Is.Not.Null);
    }

    [Test]
    public async Task Delete_Should_Answer409NamingTheRunCountAndKeepThePlan_When_RunsNameIt()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        await Seed.RunAsync(world.Acme, world.Banking, new RunRow("TR-1", 1, plan), Cancellation);
        await Seed.RunAsync(world.Acme, world.Banking, new RunRow("TR-2", 2, plan), Cancellation);

        var refused = await Api.Plans(lead).DeleteRawAsync(world.Banking, plan, Cancellation);
        var read = await Api.Plans(lead).GetRawAsync(world.Banking, plan, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        var detail = ApiClient.Deserialize<Problem>(refused).Detail;
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(detail, Does.Contain("2 test runs have"));
            Assert.That(detail, Does.Contain("Delete those runs first"));
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "deleted_at", Cancellation), Is.Null);
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK), read.Content);
        });
    }

    [Test]
    public async Task Delete_Should_Answer204_When_TheOnlyRunIsDeleted()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        await Seed.RunAsync(world.Acme, world.Banking, new RunRow("TR-1", 1, plan, Deleted: true), Cancellation);

        var deleted = await Api.Plans(lead).DeleteRawAsync(world.Banking, plan, Cancellation);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
    }

    [Test]
    public async Task Delete_Should_Answer404_When_ThePlanIsDeletedASecondTime()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var first = await Api.Plans(lead).DeleteRawAsync(world.Banking, plan, Cancellation);

        var second = await Api.Plans(lead).DeleteRawAsync(world.Banking, plan, Cancellation);

        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), first.Content);
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), second.Content);
    }

    [Test]
    public async Task Delete_Should_Answer404AndKeepThePlan_When_ItIsASiblingProjects()
    {
        var theirs = await flow.PlanAsync(lead, world.Mobile, "Mobile 1.0");

        var refused = await Api.Plans(lead).DeleteRawAsync(world.Banking, theirs, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
        Assert.That(await PlanRows.ColumnAsync(world.Acme, theirs, "deleted_at", Cancellation), Is.Null);
    }

    [Test]
    public async Task Archiving_Should_LeaveTheListAndKeepTheApproval_When_AnApprovedPlanIsArchived()
    {
        var plan = await flow.ApprovedPlanAsync(lead, world.Banking, "Release 4.3");

        var archived = await Api.Plans(lead).SetArchivedAsync(world.Banking, plan, true, HttpStatusCode.OK, Cancellation);
        var working = await Api.Plans(lead).ListAsync(world.Banking, false, HttpStatusCode.OK, Cancellation);
        var everything = await Api.Plans(lead).ListAsync(world.Banking, true, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(archived.Archived, Is.True);
            Assert.That(archived.Status, Is.EqualTo(TestPlanSummaryStatus.APPROVED), "archiving must not unsay an approval");
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "status", Cancellation), Is.EqualTo("APPROVED"));
            Assert.That(working.Select(listed => listed.Id), Does.Not.Contain(plan));
            Assert.That(everything.Select(listed => listed.Id), Does.Contain(plan), "a widening, not a filter");
        });
    }

    [Test]
    public async Task Archiving_Should_StillServeTheDetail_When_ThePlanIsArchived()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        await Api.Plans(lead).SetArchivedAsync(world.Banking, plan, true, HttpStatusCode.OK, Cancellation);

        var read = await Api.Plans(lead).GetAsync(world.Banking, plan, Cancellation);

        Assert.That(read.Archived, Is.True);
    }

    [Test]
    public async Task Archiving_Should_PutThePlanBack_When_ItIsUnarchived()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        await Api.Plans(lead).SetArchivedAsync(world.Banking, plan, true, HttpStatusCode.OK, Cancellation);

        var restored = await Api.Plans(lead).SetArchivedAsync(world.Banking, plan, false, HttpStatusCode.OK, Cancellation);
        var working = await Api.Plans(lead).ListAsync(world.Banking, false, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(restored.Archived, Is.False);
            Assert.That(working.Select(listed => listed.Id), Does.Contain(plan));
        });
    }

    [Test]
    public async Task Archiving_Should_NotFreezeThePlan_When_AnArchivedPlanIsSubmitted()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        await Api.Plans(lead).SetArchivedAsync(world.Banking, plan, true, HttpStatusCode.OK, Cancellation);

        await flow.MoveAsync(lead, world.Banking, plan, PlanStatusInputStatus.IN_REVIEW);

        Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "status", Cancellation), Is.EqualTo("IN_REVIEW"));
    }

    [Test]
    public async Task Archiving_Should_WriteNothing_When_AnArchivedPlanIsArchivedAgain()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        await Api.Plans(lead).SetArchivedAsync(world.Banking, plan, true, HttpStatusCode.OK, Cancellation);
        var stamped = await PlanRows.ColumnAsync(world.Acme, plan, "archived_at", Cancellation);
        var updated = await PlanRows.ColumnAsync(world.Acme, plan, "updated_at", Cancellation);
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);

        await Api.Plans(lead).SetArchivedAsync(world.Banking, plan, true, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "archived_at", Cancellation), Is.EqualTo(stamped));
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "updated_at", Cancellation), Is.EqualTo(updated));
            Assert.That(await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Archiving_Should_Answer403NamingNoKey_When_AViewerArchives()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);

        var refused = await Api.Plans(viewer).SetArchivedRawAsync(world.Banking, plan, PlanBodies.Archived(true), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Body(refused), Does.Not.Contain("plan:edit"));
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "archived_at", Cancellation), Is.Null);
            Assert.That(await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Archiving_Should_BeAllowed_When_ATestEngineerArchives()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);

        await Api.Plans(engineer).SetArchivedAsync(world.Banking, plan, true, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "archived_at", Cancellation), Is.Not.Null);
            Assert.That((await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation)).Select(row => row.Action), Does.Contain("plan.archived"));
        });
    }

    [Test]
    public async Task Archiving_Should_NotMakeARefusedDeleteSucceed_When_ARunNamesThePlan()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        await Seed.RunAsync(world.Acme, world.Banking, new RunRow("TR-A65", 6501, plan), Cancellation);
        await Api.Plans(lead).SetArchivedAsync(world.Banking, plan, true, HttpStatusCode.OK, Cancellation);

        var refused = await Api.Plans(lead).DeleteRawAsync(world.Banking, plan, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("test run"));
        Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "deleted_at", Cancellation), Is.Null);
    }

    [Test]
    public async Task Archiving_Should_Answer400OnArchived_When_TheFlagIsAbsent()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");

        var refused = await Api.Plans(lead).SetArchivedRawAsync(world.Banking, plan, new CaseBody(), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "never a default: " + refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("archived"));
        Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "archived_at", Cancellation), Is.Null);
    }

    [Test]
    public async Task Archiving_Should_Answer404_When_ThePlanIsASiblingProjects()
    {
        var theirs = await flow.PlanAsync(lead, world.Mobile, "Mobile 1.0");

        var refused = await Api.Plans(lead).SetArchivedRawAsync(world.Banking, theirs, PlanBodies.Archived(true), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
        Assert.That(await PlanRows.ColumnAsync(world.Acme, theirs, "archived_at", Cancellation), Is.Null);
    }
}
