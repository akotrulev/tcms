using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// The hand-recorded <c>test_execution.duration_ms</c>. Ported from
/// <c>backend/src/test/java/com/tcms/execution/ExecutionDurationTest.java</c>.
/// </summary>
/// <remarks>
/// The body states the desired state: a duration left out clears it, as the comment beside it does; zero is a duration and
/// not an absence; a negative one is a field error gathered with every other fault. Each test seeds two fresh companies; the
/// run is created through <c>POST /runs</c> by the test that needs it.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ExecutionDurationTests : BothBackendsTest
{
    private RunWorld world = null!;
    private Guid caseId;
    private string lead = string.Empty;

    [SetUp]
    public async Task SeedTheProject()
    {
        world = await new RunSeeder(Seed, RunRows).SeedAsync("ED", Cancellation);
        lead = await IssuedSessionAsync(world.People.Lead, world.People.Acme);
        caseId = await new PlanFlow(Api, Cancellation)
            .CaseAsync(lead, world.People.Banking, world.Suites.Spare, "Refund the whole captured amount");
    }

    [Test]
    public async Task Should_KeepTheDurationItWasGiven_When_AResultIsRecorded()
    {
        var people = world.People;
        var run = await new RunFlow(Api, Seed, Cancellation)
            .RunAsync(lead, people.Banking, RunBodies.OnCases("Nightly", caseId).With("releaseVersion", "4.3"));
        var execution = await RunRows.ExecutionIdAsync(people.Acme, run.Id, caseId, Cancellation);
        var passed = await RunRows.StatusIdAsync(people.Acme, people.Banking, "PASSED", Cancellation);

        var recorded = await Api.Runs(lead).RecordAsync(
            people.Banking, run.Id, execution, ResultBodies.Timed(passed, "Took a while.", 4500), "0", HttpStatusCode.OK, Cancellation);

        var read = await Api.Runs(lead).ExecutionAsync(people.Banking, run.Id, execution, HttpStatusCode.OK, Cancellation);
        var checklist = await Api.Runs(lead).GetAsync(people.Banking, run.Id, HttpStatusCode.OK, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(recorded.DurationMs, Is.EqualTo(4500));
            Assert.That(read.DurationMs, Is.EqualTo(4500));
            Assert.That(checklist.Executions.Single(row => row.Id == execution).DurationMs, Is.EqualTo(4500));
        });
    }

    [Test]
    public async Task Should_ClearTheDuration_When_AnAmendmentLeavesItOut()
    {
        var people = world.People;
        var run = await new RunFlow(Api, Seed, Cancellation)
            .RunAsync(lead, people.Banking, RunBodies.OnCases("Nightly", caseId).With("releaseVersion", "4.3"));
        var execution = await RunRows.ExecutionIdAsync(people.Acme, run.Id, caseId, Cancellation);
        var passed = await RunRows.StatusIdAsync(people.Acme, people.Banking, "PASSED", Cancellation);
        var failed = await RunRows.StatusIdAsync(people.Acme, people.Banking, "FAILED", Cancellation);
        await Api.Runs(lead).RecordAsync(
            people.Banking, run.Id, execution, ResultBodies.Timed(passed, "Took a while.", 4500), "0", HttpStatusCode.OK, Cancellation);

        var amended = await Api.Runs(lead).RecordRawAsync(
            people.Banking, run.Id, execution, ResultBodies.Verdict(failed, "Actually it failed."), "1", Cancellation);

        var read = await Api.Runs(lead).ExecutionAsync(people.Banking, run.Id, execution, HttpStatusCode.OK, Cancellation);
        Assert.That(amended.StatusCode, Is.EqualTo(HttpStatusCode.OK), amended.Content);
        Assert.Multiple(() =>
        {
            Assert.That(new ServedJson(ApiClient.Body(amended)).NullNames(), Does.Contain("durationMs"));
            Assert.That(read.DurationMs, Is.Null);
        });
    }

    [Test]
    public async Task Should_StoreZero_When_TheDurationIsZero()
    {
        var people = world.People;
        var run = await new RunFlow(Api, Seed, Cancellation)
            .RunAsync(lead, people.Banking, RunBodies.OnCases("Nightly", caseId).With("releaseVersion", "4.3"));
        var execution = await RunRows.ExecutionIdAsync(people.Acme, run.Id, caseId, Cancellation);
        var passed = await RunRows.StatusIdAsync(people.Acme, people.Banking, "PASSED", Cancellation);

        var recorded = await Api.Runs(lead).RecordAsync(
            people.Banking, run.Id, execution, ResultBodies.Timed(passed, null, 0), "0", HttpStatusCode.OK, Cancellation);

        var read = await Api.Runs(lead).ExecutionAsync(people.Banking, run.Id, execution, HttpStatusCode.OK, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(recorded.DurationMs, Is.Zero);
            Assert.That(read.DurationMs, Is.Zero);
        });
    }

    [Test]
    public async Task Should_GatherANegativeDurationWithTheOtherFault_When_BothAreWrong()
    {
        var people = world.People;
        var run = await new RunFlow(Api, Seed, Cancellation)
            .RunAsync(lead, people.Banking, RunBodies.OnCases("Nightly", caseId).With("releaseVersion", "4.3"));
        var execution = await RunRows.ExecutionIdAsync(people.Acme, run.Id, caseId, Cancellation);

        var refused = await Api.Runs(lead).RecordRawAsync(
            people.Banking, run.Id, execution, ResultBodies.Timed(Ids.NewId(), null, -1), "0", Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        var read = await Api.Runs(lead).ExecutionAsync(people.Banking, run.Id, execution, HttpStatusCode.OK, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.FieldErrors(refused, "durationMs"), Is.EqualTo(new[] { "A duration cannot be negative." }));
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("statusId"));
            Assert.That(read.DurationMs, Is.Null);
        });
    }
}
