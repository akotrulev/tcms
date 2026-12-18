using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// <c>POST /projects/{projectId}/runs/{runId}/executions/bulk</c>: handing a run's checklist out in one act. Ported from
/// <c>backend/src/test/java/com/tcms/execution/ExecutionBulkAssignTest.java</c>.
/// </summary>
/// <remarks>
/// What the Java class holds: determinism is this operation's idempotency (no <c>Idempotency-Key</c>); a bad assignee refuses
/// the act while a stale execution id skips one row; and one audit row per target, all of one act sharing one bulk operation id.
/// Each test seeds two fresh companies and twelve cases. Differs from the Java class: the runs are created by the test that needs
/// them, so the anonymous call needs none, and audit rows are marked and read forward instead of deleted. Added: the anonymous
/// <c>401</c>.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ExecutionBulkAssignTests : BothBackendsTest
{
    private BulkAssignWorld world = null!;
    private RunFlow flow = null!;
    private IReadOnlyList<Guid> cases = null!;
    private Guid configuration;
    private string lead = string.Empty;
    private string onlooker = string.Empty;

    [SetUp]
    public async Task SeedTheChecklist()
    {
        world = await new BulkAssignSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        onlooker = await IssuedSessionAsync(world.Onlooker, world.Acme);
        configuration = await RunRows.DefaultConfigurationAsync(world.Acme, world.Atlas, Cancellation);
        flow = new RunFlow(Api, Seed, Cancellation);
        cases = await flow.NumberedCasesAsync(lead, world, 12);
    }

    [Test]
    public async Task Assign_Should_PutEveryRowOnThatPerson_When_ASelectionIsAssigned()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);

        var result = await Api.Runs(lead).BulkAsync(
            world.Atlas, runs.Run, RunBodies.Assign(runs.Rows, world.Ana, false), HttpStatusCode.OK, Cancellation);

        Assert.That(result.Changed, Has.Count.EqualTo(12));
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(result.Total, Is.EqualTo(12));
            Assert.That(result.DryRun, Is.False);
            Assert.That(result.Unchanged, Is.Empty);
            Assert.That(result.Skipped, Is.Empty);
            Assert.That(result.BulkOperationId, Is.Not.Null, "a commit that moved rows names the operation its audit rows share");
            Assert.That(result.Changed.Select(change => change.AssigneeId), Is.All.EqualTo(world.Ana));
            Assert.That(result.Changed.Select(change => change.AssigneeName), Is.All.EqualTo("A. Ana"));
            Assert.That(result.Changed.Select(change => change.CaseKey), Is.All.StartsWith("TC-"));
            Assert.That(
                (await RunRows.AssigneesAsync(world.Acme, runs.Run, Cancellation)).Values, Is.All.EqualTo(world.Ana));
        });
    }

    [Test]
    public async Task DryRun_Should_WriteNothing_When_TrueOrAbsent()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);
        var mark = await RunRows.ExecutionAuditAsync(world.Acme, Cancellation);

        var explicitly = await Api.Runs(lead).BulkAsync(
            world.Atlas, runs.Run, RunBodies.Assign(runs.Rows, world.Ana, true), HttpStatusCode.OK, Cancellation);
        var implied = await Api.Runs(lead).BulkAsync(
            world.Atlas, runs.Run, RunBodies.Assign(runs.Rows, world.Ana, true).Without("dryRun"), HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(explicitly.DryRun, Is.True);
            Assert.That(explicitly.Changed, Has.Count.EqualTo(12));
            Assert.That(explicitly.BulkOperationId, Is.Null, "nothing happened, so there is no operation to name");
            Assert.That(implied.DryRun, Is.True, "an omitted dryRun is a preview");
            Assert.That((await RunRows.AssigneesAsync(world.Acme, runs.Run, Cancellation)).Values, Is.All.Null);
            Assert.That(await RunRows.ExecutionAuditSinceAsync(world.Acme, mark, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Assign_Should_TakeEveryRowOffEverybody_When_TheAssigneeIsNull()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);
        await Api.Runs(lead).BulkAsync(
            world.Atlas, runs.Run, RunBodies.Assign(runs.Rows, world.Ana, false), HttpStatusCode.OK, Cancellation);
        var mark = await RunRows.ExecutionAuditAsync(world.Acme, Cancellation);

        var result = await Api.Runs(lead).BulkAsync(
            world.Atlas, runs.Run, RunBodies.Assign(runs.Rows, null, false), HttpStatusCode.OK, Cancellation);

        var trail = await RunRows.ExecutionAuditSinceAsync(world.Acme, mark, Cancellation);
        Assert.That(trail, Has.Count.EqualTo(12));
        var expected = $"{{\"from\":\"{world.Ana:D}\",\"to\":null}}";
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(result.Changed, Has.Count.EqualTo(12));
            Assert.That(result.Changed.Select(change => change.AssigneeId), Is.All.Null);
            Assert.That(result.Changed.Select(change => change.AssigneeName), Is.All.Null);
            Assert.That((await RunRows.AssigneesAsync(world.Acme, runs.Run, Cancellation)).Values, Is.All.Null);
            Assert.That(trail.Select(row => row.Action), Is.All.EqualTo("execution.unassigned"));
            Assert.That(trail.Select(row => RunProbe.SameDocument(row.Changes, expected)), Is.All.True);
        });
    }

    [Test]
    public async Task Assign_Should_ReportRowsUnchangedAndAuditNothing_When_TheyAlreadyHoldThatPerson()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);
        var mark = await RunRows.ExecutionAuditAsync(world.Acme, Cancellation);
        var body = RunBodies.Assign(runs.Rows, world.Ana, false);
        await Api.Runs(lead).BulkAsync(world.Atlas, runs.Run, body, HttpStatusCode.OK, Cancellation);
        var written = await RunRows.ExecutionAuditSinceAsync(world.Acme, mark, Cancellation);

        var again = await Api.Runs(lead).BulkAsync(world.Atlas, runs.Run, body, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(written, Has.Count.EqualTo(12));
            Assert.That(again.Changed, Is.Empty);
            Assert.That(again.Unchanged, Has.Count.EqualTo(12));
            Assert.That(again.BulkOperationId, Is.Null, "naming a group with no members would be a lie");
            Assert.That(await RunRows.ExecutionAuditSinceAsync(world.Acme, mark, Cancellation), Has.Count.EqualTo(12));
        });
    }

    [Test]
    public async Task Distribute_Should_RoundRobinInRunOrder_When_TwelveRowsGoToFivePeople()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);
        var people = new[] { world.Ana, world.Ben, world.Cho, world.Dev, world.Eve };

        var result = await Api.Runs(lead).BulkAsync(
            world.Atlas, runs.Run, RunBodies.Distribute(runs.Rows, people, false), HttpStatusCode.OK, Cancellation);

        var landed = await RunRows.AssigneesAsync(world.Acme, runs.Run, Cancellation);
        Assert.That(result.Changed, Has.Count.EqualTo(12));
        Assert.That(
            runs.Rows.Select(row => landed[row]),
            Is.EqualTo(new Guid?[]
            {
                world.Ana, world.Ben, world.Cho, world.Dev, world.Eve,
                world.Ana, world.Ben, world.Cho, world.Dev, world.Eve,
                world.Ana, world.Ben,
            }),
            "the first two in the caller's list hold the remainder, and the server never sorts it");
    }

    [Test]
    public async Task Distribute_Should_SplitByTheRunsOrder_When_TheSelectionIsListedShuffled()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);
        var people = new[] { world.Ana, world.Ben, world.Cho, world.Dev, world.Eve };
        var shuffled = new[] { 7, 2, 11, 0, 9, 4, 1, 10, 5, 8, 3, 6 }.Select(index => runs.Rows[index]).ToList();

        await Api.Runs(lead).BulkAsync(
            world.Atlas, runs.Run, RunBodies.Distribute(shuffled, people, false), HttpStatusCode.OK, Cancellation);

        var landed = await RunRows.AssigneesAsync(world.Acme, runs.Run, Cancellation);
        Assert.That(
            runs.Rows.Select(row => landed[row]),
            Is.EqualTo(new Guid?[]
            {
                world.Ana, world.Ben, world.Cho, world.Dev, world.Eve,
                world.Ana, world.Ben, world.Cho, world.Dev, world.Eve,
                world.Ana, world.Ben,
            }),
            "a round robin over the request array would give two coordinators different splits of one selection");
    }

    [Test]
    public async Task Distribute_Should_ChangeNothingAndWriteNoSecondOperation_When_Repeated()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);
        var mark = await RunRows.ExecutionAuditAsync(world.Acme, Cancellation);
        var body = RunBodies.Distribute(runs.Rows, [world.Ana, world.Ben, world.Cho, world.Dev, world.Eve], false);
        await Api.Runs(lead).BulkAsync(world.Atlas, runs.Run, body, HttpStatusCode.OK, Cancellation);
        var afterFirst = await RunRows.ExecutionAuditSinceAsync(world.Acme, mark, Cancellation);

        var replay = await Api.Runs(lead).BulkAsync(world.Atlas, runs.Run, body, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(afterFirst, Has.Count.EqualTo(12));
            Assert.That(replay.Changed, Is.Empty);
            Assert.That(replay.Unchanged, Has.Count.EqualTo(12));
            Assert.That(replay.BulkOperationId, Is.Null);
            Assert.That(
                await RunRows.ExecutionAuditSinceAsync(world.Acme, mark, Cancellation),
                Has.Count.EqualTo(12),
                "this is what replaces an idempotency key");
        });
    }

    [Test]
    public async Task Distribute_Should_LeaveTheTailWithNothing_When_ThereAreMorePeopleThanRows()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);
        var rows = runs.Rows.Take(3).ToList();
        var people = new[] { world.Ana, world.Ben, world.Cho, world.Dev, world.Eve };

        var result = await Api.Runs(lead).BulkAsync(
            world.Atlas, runs.Run, RunBodies.Distribute(rows, people, false), HttpStatusCode.OK, Cancellation);

        var landed = await RunRows.AssigneesAsync(world.Acme, runs.Run, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(result.Total, Is.EqualTo(3));
            Assert.That(result.Changed, Has.Count.EqualTo(3));
            Assert.That(rows.Select(row => landed[row]), Is.EqualTo(new Guid?[] { world.Ana, world.Ben, world.Cho }));
            Assert.That(landed.Values, Has.None.EqualTo(world.Dev));
            Assert.That(landed.Values, Has.None.EqualTo(world.Eve));
        });
    }

    [Test]
    public async Task Refusal_Should_Answer400AndWriteNothing_When_AnAssigneeIsNoActiveMember()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);
        await Api.Runs(lead).BulkAsync(
            world.Atlas, runs.Run, RunBodies.Assign(runs.Rows, world.Ana, false), HttpStatusCode.OK, Cancellation);
        var mark = await RunRows.ExecutionAuditAsync(world.Acme, Cancellation);

        var stranger = await Api.Runs(lead).BulkRawAsync(
            world.Atlas, runs.Run, RunBodies.Distribute(runs.Rows, [world.Ana, world.Stranger], false), Cancellation);
        var invitee = await Api.Runs(lead).BulkRawAsync(
            world.Atlas, runs.Run, RunBodies.Distribute(runs.Rows, [world.Ana, world.Invitee], false), Cancellation);

        Assert.That(stranger.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), stranger.Content);
        Assert.That(invitee.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), invitee.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(stranger), Does.Contain("payload.assigneeIds"));
            Assert.That(ApiClient.ErrorFields(invitee), Does.Contain("payload.assigneeIds"));
            Assert.That((await RunRows.AssigneesAsync(world.Acme, runs.Run, Cancellation)).Values, Is.All.EqualTo(world.Ana));
            Assert.That(await RunRows.ExecutionAuditSinceAsync(world.Acme, mark, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Skip_Should_SkipTheRowAndAssignTheRest_When_AnExecutionIsNotOfThisRun()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);
        var nowhere = Ids.NewId();
        var selection = runs.Rows.Append(runs.FrozenExecution).Append(nowhere).ToList();

        var result = await Api.Runs(lead).BulkAsync(
            world.Atlas, runs.Run, RunBodies.Assign(selection, world.Ana, false), HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(result.Total, Is.EqualTo(14));
            Assert.That(result.Changed, Has.Count.EqualTo(12));
            Assert.That(result.Skipped.Select(row => row.ExecutionId), Is.EquivalentTo(new[] { runs.FrozenExecution, nowhere }));
            Assert.That(result.Skipped.Select(row => row.Reason), Is.All.Not.Empty, "a reason a dialog can print");
            Assert.That((await RunRows.AssigneesAsync(world.Acme, runs.Run, Cancellation)).Values, Is.All.EqualTo(world.Ana));
        });
    }

    [Test]
    public async Task Refusal_Should_Answer403AndWriteNothing_When_TheCallerHasNoRunExecute()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);
        var mark = await RunRows.ExecutionAuditAsync(world.Acme, Cancellation);

        var refused = await Api.Runs(onlooker).BulkRawAsync(
            world.Atlas, runs.Run, RunBodies.Assign(runs.Rows, world.Ana, false), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That((await RunRows.AssigneesAsync(world.Acme, runs.Run, Cancellation)).Values, Is.All.Null);
            Assert.That(await RunRows.ExecutionAuditSinceAsync(world.Acme, mark, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Refusal_Should_Answer409NamingReopening_When_TheRunHasEnded()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);
        var mark = await RunRows.ExecutionAuditAsync(world.Acme, Cancellation);

        var refused = await Api.Runs(lead).BulkRawAsync(
            world.Atlas, runs.ClosedRun, RunBodies.Assign([runs.FrozenExecution], world.Ana, false), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("Reopen"));
            Assert.That(await RunRows.ExecutionAuditSinceAsync(world.Acme, mark, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Refusal_Should_Answer401_When_TheCallCarriesNoToken()
    {
        var body = RunBodies.Assign([Ids.NewId()], world.Ana, false);

        var refused = await Api.Runs(string.Empty).BulkRawAsync(world.Atlas, Ids.NewId(), body, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Trail_Should_ShareOneOperationIdPerAct_When_TwoActsAreWritten()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);
        var mark = await RunRows.ExecutionAuditAsync(world.Acme, Cancellation);

        var first = await Api.Runs(lead).BulkAsync(
            world.Atlas,
            runs.Run,
            RunBodies.Distribute(runs.Rows, [world.Ana, world.Ben, world.Cho, world.Dev, world.Eve], false),
            HttpStatusCode.OK,
            Cancellation);
        var afterFirst = await RunRows.ExecutionAuditSinceAsync(world.Acme, mark, Cancellation);
        var second = await Api.Runs(lead).BulkAsync(
            world.Atlas, runs.Run, RunBodies.Assign(runs.Rows, world.Ana, false), HttpStatusCode.OK, Cancellation);
        var all = await RunRows.ExecutionAuditSinceAsync(world.Acme, mark, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(afterFirst, Has.Count.EqualTo(12));
            Assert.That(afterFirst.Select(row => row.Target), Is.EquivalentTo(runs.Rows), "one audit row per target");
            Assert.That(afterFirst.Select(row => row.BulkOperationId), Is.All.EqualTo(first.BulkOperationId));
            Assert.That(first.BulkOperationId, Is.Not.Null);
            Assert.That(all, Has.Count.EqualTo(21), "the three rows the distribute put on Ana are unchanged and audit nothing");
            Assert.That(all.Select(row => row.BulkOperationId).Distinct(), Is.EquivalentTo(new[] { first.BulkOperationId, second.BulkOperationId }));
            Assert.That(second.BulkOperationId, Is.Not.EqualTo(first.BulkOperationId));
        });
    }

    [Test]
    public async Task Trail_Should_RecordWhatASingleAssignRecords_When_TheRowGoesThroughTheBulkEndpoint()
    {
        var runs = await flow.BulkRunsAsync(lead, world, cases, configuration);
        var mark = await RunRows.ExecutionAuditAsync(world.Acme, Cancellation);
        await Api.Runs(lead).AssignAsync(
            world.Atlas, runs.Run, runs.Rows[0], RunBodies.Assignee(world.Ana), HttpStatusCode.OK, Cancellation);

        await Api.Runs(lead).BulkAsync(
            world.Atlas, runs.Run, RunBodies.Assign([runs.Rows[1]], world.Ana, false), HttpStatusCode.OK, Cancellation);

        var trail = await RunRows.ExecutionAuditSinceAsync(world.Acme, mark, Cancellation);
        Assert.That(trail, Has.Count.EqualTo(2));
        var single = trail.Single(row => row.BulkOperationId is null);
        var bulk = trail.Single(row => row.BulkOperationId is not null);
        var expected = $"{{\"from\":null,\"to\":\"{world.Ana:D}\"}}";
        Assert.Multiple(() =>
        {
            Assert.That(single.Action, Is.EqualTo("execution.assigned"));
            Assert.That(bulk.Action, Is.EqualTo("execution.assigned"), "a second verb would split every 'who took this off Ana' query");
            Assert.That(RunProbe.SameDocument(single.Changes, expected), Is.True, single.Changes);
            Assert.That(RunProbe.SameDocument(bulk.Changes, expected), Is.True, bulk.Changes);
        });
    }
}
