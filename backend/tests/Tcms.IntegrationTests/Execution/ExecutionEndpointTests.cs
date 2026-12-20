using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// The execution module over HTTP — plans, runs, the pinned execution, and the writes against it. Ported from
/// <c>backend/src/test/java/com/tcms/execution/ExecutionEndpointTest.java</c>, one nested fixture per Java nested class,
/// under the Java name.
/// </summary>
/// <remarks>
/// <para>What the Java class caught: an execution rendering the case as it is now instead of the pinned version; a renamed
/// snapshot member; recording and amending on one permission; <c>If-Match</c> ignored; a plan's case count taken from its
/// scope lines; and the second gate missing from a two-segment path.</para>
/// <para>Differs from the Java class: each test seeds two fresh companies, the reset the Java made between tests; audit and
/// outbox rows are marked and read forward instead of deleted; and the three tests that drove the run repository
/// (§155's races) make the same interleave over HTTP, holding the run's row in a second writer
/// (<see cref="RunRowLock"/>). The three backstop tests hand the event to the target's dispatcher instead of calling the
/// handler. Added: an anonymous <c>401</c> for each operation.</para>
/// </remarks>
public static partial class ExecutionEndpointTests
{
    /// <summary>Company, then the project grant, then the path's own segments; an unreachable target is always <c>404</c>.</summary>
    public sealed class Gates : ExecutionEndpointFixture
    {
        [Test]
        public async Task Should_Answer200OnAllFiveReads_When_ATestLeadReads()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var plans = await Api.Plans(Lead).ListRawAsync(People.Banking, false, Cancellation);
            var plan = await Api.Plans(Lead).GetRawAsync(People.Banking, sheet.Plan, Cancellation);
            var runs = await Api.Runs(Lead).ListRawAsync(People.Banking, Cancellation);
            var run = await Api.Runs(Lead).GetRawAsync(People.Banking, sheet.Run, Cancellation);
            var execution = await Api.Runs(Lead).ExecutionRawAsync(People.Banking, sheet.Run, sheet.ExecA, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(plans.StatusCode, Is.EqualTo(HttpStatusCode.OK), "plans: " + plans.Content);
                Assert.That(plan.StatusCode, Is.EqualTo(HttpStatusCode.OK), "plan: " + plan.Content);
                Assert.That(runs.StatusCode, Is.EqualTo(HttpStatusCode.OK), "runs: " + runs.Content);
                Assert.That(run.StatusCode, Is.EqualTo(HttpStatusCode.OK), "run: " + run.Content);
                Assert.That(execution.StatusCode, Is.EqualTo(HttpStatusCode.OK), "execution: " + execution.Content);
            });
        }

        [Test]
        public async Task Should_Answer200_When_AReaderReadsARunAndAnExecution()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var run = await Api.Runs(Reader).GetRawAsync(People.Banking, sheet.Run, Cancellation);
            var execution = await Api.Runs(Reader).ExecutionRawAsync(People.Banking, sheet.Run, sheet.ExecA, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(run.StatusCode, Is.EqualTo(HttpStatusCode.OK), run.Content);
                Assert.That(execution.StatusCode, Is.EqualTo(HttpStatusCode.OK), execution.Content);
            });
        }

        [Test]
        public async Task Should_Answer404OnEveryRead_When_AMemberHoldsNoGrant()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var plans = await Api.Plans(NoGrant).ListRawAsync(People.Banking, false, Cancellation);
            var runs = await Api.Runs(NoGrant).ListRawAsync(People.Banking, Cancellation);
            var run = await Api.Runs(NoGrant).GetRawAsync(People.Banking, sheet.Run, Cancellation);
            var execution = await Api.Runs(NoGrant).ExecutionRawAsync(People.Banking, sheet.Run, sheet.ExecA, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(plans.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "plans: " + plans.Content);
                Assert.That(runs.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "runs: " + runs.Content);
                Assert.That(run.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "run: " + run.Content);
                Assert.That(execution.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "execution: " + execution.Content);
            });
        }

        [Test]
        public async Task Should_Answer404_When_TheOtherCompanyReads()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var runs = await Api.Runs(Outsider).ListRawAsync(People.Banking, Cancellation);
            var run = await Api.Runs(Outsider).GetRawAsync(People.Banking, sheet.Run, Cancellation);
            var execution = await Api.Runs(Outsider).ExecutionRawAsync(People.Banking, sheet.Run, sheet.ExecA, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(runs.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "runs: " + runs.Content);
                Assert.That(run.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "run: " + run.Content);
                Assert.That(execution.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "execution: " + execution.Content);
            });
        }

        [Test]
        public async Task Should_ShowEachCompanyOnlyItsOwnRun_When_BothRead()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var theirs = await Api.Runs(Lead).GetRawAsync(People.UmbraBanking, sheet.UmbraRun, Cancellation);
            var listed = await Api.Runs(Outsider).ListRawAsync(People.UmbraBanking, Cancellation);

            Assert.That(listed.StatusCode, Is.EqualTo(HttpStatusCode.OK), listed.Content);
            Assert.Multiple(() =>
            {
                Assert.That(theirs.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), theirs.Content);
                Assert.That(ApiClient.Deserialize<List<TestRun>>(listed).Select(run => run.Id), Is.EqualTo(new[] { sheet.UmbraRun }));
            });
        }

        [Test]
        public async Task Should_Answer404_When_ASiblingProjectsRunOrPlanIsReadThroughThisProject()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var run = await Api.Runs(Lead).GetRawAsync(People.Banking, sheet.MobileRun, Cancellation);
            var plan = await Api.Plans(Lead).GetRawAsync(People.Banking, sheet.MobilePlan, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(run.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "run: " + run.Content);
                Assert.That(plan.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "plan: " + plan.Content);
            });
        }

        [Test]
        public async Task Should_Answer404_When_AnotherRunsExecutionIsReadThroughThisRun()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var throughThisRun = await Api.Runs(Lead).ExecutionRawAsync(People.Banking, sheet.Run, sheet.ExecOld, Cancellation);
            var throughItsOwn = await Api.Runs(Lead).ExecutionRawAsync(People.Banking, sheet.OldRun, sheet.ExecOld, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(throughThisRun.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), throughThisRun.Content);
                Assert.That(throughItsOwn.StatusCode, Is.EqualTo(HttpStatusCode.OK), throughItsOwn.Content);
            });
        }

        [Test]
        public async Task Should_Answer404_When_AnyPathSegmentNamesNothing()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var absent = Ids.NewId();

            var plan = await Api.Plans(Lead).GetRawAsync(People.Banking, absent, Cancellation);
            var run = await Api.Runs(Lead).GetRawAsync(People.Banking, absent, Cancellation);
            var execution = await Api.Runs(Lead).ExecutionRawAsync(People.Banking, sheet.Run, absent, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(plan.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "plan: " + plan.Content);
                Assert.That(run.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "run: " + run.Content);
                Assert.That(execution.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "execution: " + execution.Content);
            });
        }

        [Test]
        public async Task Should_Answer401_When_AnExecutionReadCarriesNoToken()
        {
            var refused = await Api.Runs(string.Empty).ExecutionRawAsync(People.Banking, Ids.NewId(), Ids.NewId(), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }

    /// <summary>An execution shows the case as it was.</summary>
    public sealed class ThePin : ExecutionEndpointFixture
    {
        [Test]
        public async Task Should_ServeThePinnedVersionsSteps_When_TheExecutionIsRead()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var execution = await Api.Runs(Lead).ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);

            Assert.That(execution.Steps, Has.Count.EqualTo(2));
            Assert.Multiple(() =>
            {
                Assert.That(execution.CaseVersionNo, Is.EqualTo(1));
                Assert.That(execution.StepFormat, Is.EqualTo(StepFormat.STRUCTURED));
                Assert.That(execution.Steps.Select(step => step.Action), Is.EqualTo(new[] { "Open the refund screen", "Submit" }));
                Assert.That(execution.Steps[0].StepId, Is.Not.EqualTo(Guid.Empty));
            });
        }

        [Test]
        public async Task Should_KeepTheOldTitleAndSteps_When_TheCaseIsEditedAfterwards()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var steps = await new ExecutionFlow(Api, Cancellation).StepIdsAsync(Lead, People.Banking, sheet.Run, sheet.ExecA);
            var rewrite = CaseBody.NewCase("Rewritten after the run", World.Suites.Refunds)
                .With("steps", new[] { CaseBody.Step(steps[0], "Rewritten step 1"), CaseBody.Step(steps[1], "Rewritten step 2") })
                .With("changeComment", "Rewritten");
            var edited = await Api.Cases(Lead)
                .UpdateJsonAsync(People.Banking, Cases.CaseA, rewrite, null, HttpStatusCode.OK, Cancellation);

            var execution = await Api.Runs(Lead).ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(edited.CurrentVersionNo, Is.EqualTo(2), "the fixture needs a genuine second version");
                Assert.That(execution.CaseVersionNo, Is.EqualTo(1));
                Assert.That(execution.CaseTitle, Is.EqualTo("Refund the whole captured amount"));
                Assert.That(execution.Steps.Select(step => step.Action), Is.EqualTo(new[] { "Open the refund screen", "Submit" }));
            });
        }

        [Test]
        public async Task Should_ServeTheCaseKeyAndLinkTheLiveCase_When_TheExecutionIsRead()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var execution = await Api.Runs(Lead).ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(execution.CaseKey, Is.EqualTo("TC-1"));
                Assert.That(execution.CaseId, Is.EqualTo(Cases.CaseA));
            });
        }
    }
}
