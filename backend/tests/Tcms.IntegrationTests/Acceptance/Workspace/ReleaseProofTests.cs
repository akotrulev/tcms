using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.Project;

namespace Tcms.IntegrationTests.Acceptance.Workspace;

/// <summary><c>getReleaseProof</c> (spec <c>docs/specs/2026-12-25-sprint-and-testing-workspace-design.md</c>, "The rules → Proof").</summary>
public sealed class ReleaseProofTests : ProofTest
{
    [Test, Category("AC9"), Category("AC18"), Category("AC19"), Category("AC22")]
    public async Task Should_GiveEveryStateTheTotalsAndTheOrder_When_AnOpenReleaseHoldsOneOfEach()
    {
        var card = await ReleaseCaseCreateAsync("Pay by card");
        var saved = await ReleaseCaseCreateAsync("Pay with a saved card");
        var refund = await ReleaseCaseCreateAsync("Refund a payment");
        var partial = await ReleaseCaseCreateAsync("Refund a part of a payment");
        var export = await ReleaseCaseCreateAsync("Export payments");
        var filter = await ReleaseCaseCreateAsync("Filter payments");
        var receipt = await ReleaseCaseCreateAsync("Email a receipt");
        var subTasks = await ReleaseCaseCreateAsync("Sign in with a passkey");
        var spiked = await ReleaseCaseCreateAsync("Measure the gateway");
        var proven = await VerdictDoneAsync("Card payments", Payments);
        var failing = await VerdictDoneAsync("Refunds", Payments);
        var toTest = await VerdictDoneAsync("Exports", Payments);
        var bare = await VerdictDoneAsync("Copy tidy-up", Payments);
        var targeting = await FileAsync("Task", "Receipts", Payments);
        await TargetingAsync(targeting, Backend);
        var story = await ReleaseCaseStoryAsync("Passkeys");
        var subTask = await ReleaseCaseSubTaskAsync(story, "Passkey screen");
        var spike = await FileAsync("Spike", "Gateway latency", Payments);
        await InAsync(spike, Backend);
        await DoneAsync(spike);
        await ReleaseCaseLinkAsync(proven, card, saved);
        await ReleaseCaseLinkAsync(failing, refund, partial);
        await ReleaseCaseLinkAsync(toTest, export, filter);
        await ReleaseCaseLinkAsync(targeting, receipt);
        await ReleaseCaseLinkAsync(subTask, subTasks);
        await ReleaseCaseLinkAsync(spike, spiked);
        await ProofEstimateAsync(refund, 90);
        await ProofEstimateAsync(export, null);
        var run = await ProofRunAsync("4471", card, saved, refund, partial, export, filter, receipt, subTasks, spiked);
        foreach (var passed in new[] { card, saved, partial, filter, receipt, subTasks })
        {
            await ProofRecordAsync(World.Member, run, passed, "PASSED");
        }

        await ProofRecordAsync(World.Member, run, refund, "FAILED");
        await ProofRecordAsync(World.Member, run, spiked, "FAILED");

        var proof = await ProofReadAsync(Release);

        var totals = proof.Totals;
        var failed = ProofRow(proof, failing).Cases.Single(item => item.CaseKey == refund.Key);
        var unrun = ProofRow(proof, toTest).Cases.Single(item => item.CaseKey == export.Key);
        Assert.Multiple(() =>
        {
            Assert.That(
                (proof.ReleaseId, proof.ProjectId, proof.StackId, proof.StackName, proof.Version, proof.Status, proof.TargetDate),
                Is.EqualTo((Release, World.Project, Backend.Stack, "Backend", "2.4.0", ReleaseStatus.OPEN, (DateTimeOffset?)null)));
            Assert.That(proof.Verdict, Is.EqualTo(ProofVerdict.NOT_READY));
            Assert.That(
                proof.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { failing, toTest, targeting, bare, proven, story }));
            Assert.That(
                proof.Issues.Select(issue => issue.Proof),
                Is.EqualTo(new[]
                {
                    ProofState.FAILING, ProofState.TO_TEST, ProofState.TO_TEST, ProofState.NO_CASES, ProofState.PROVEN,
                    ProofState.PROVEN,
                }));
            Assert.That(
                (totals.Issues, totals.Built, totals.Proven, totals.Failing, totals.ToTest, totals.NoCases, totals.Blocked),
                Is.EqualTo((6, 5, 2, 1, 2, 1, 0)));
            Assert.That(
                (totals.Cases.Total, totals.Cases.Passed, totals.Cases.Failed, totals.Cases.BlockedOrSkipped,
                    totals.Cases.NotRun, totals.Cases.Stale),
                Is.EqualTo((8, 6, 1, 0, 1, 0)));
            Assert.That(ProofRow(proof, targeting).ReleaseState, Is.EqualTo(IssueReleaseState.TARGETING));
            Assert.That(ProofRow(proof, story).Cases.Select(item => item.CaseKey), Is.EqualTo(new[] { subTasks.Key }));
            Assert.That(
                (failed.Outcome, failed.RunId, failed.RunKey, failed.ExecutionId, failed.Build, failed.ExecutedBy?.Id,
                    failed.ExecutedAt, failed.EstimatedDurationSec),
                Is.EqualTo((
                    ReleaseCaseOutcome.FAILED, (Guid?)run.Id, run.Key, (Guid?)run.Executions[refund.Id], "4471",
                    (Guid?)World.Member.Id, (DateTimeOffset?)TargetNow, (int?)90)));
            Assert.That(
                (unrun.Outcome, unrun.RunId, unrun.ExecutionId, unrun.Build, unrun.ExecutedBy, unrun.ExecutedAt,
                    unrun.EstimatedDurationSec),
                Is.EqualTo((
                    ReleaseCaseOutcome.NOT_RUN, (Guid?)null, (Guid?)null, (string?)null, (UserRef?)null, (DateTimeOffset?)null,
                    (int?)null)));
            Assert.That(ProofRow(proof, failing).OpenRun?.RunKey, Is.EqualTo(run.Key));
            Assert.That(ProofRow(proof, bare).OpenRun, Is.Null);
        });
    }

    [Test, Category("AC9")]
    public async Task Should_NameTheRunOfTheCasesLeft_When_OneCaseHasAlreadyPassed()
    {
        var done = await ReleaseCaseCreateAsync("Refund a payment");
        var partial = await ReleaseCaseCreateAsync("Refund a part of a payment");
        var export = await ReleaseCaseCreateAsync("Export payments");
        var story = await VerdictDoneAsync("Refunds", Payments);
        await ReleaseCaseLinkAsync(story, done, partial, export);
        await ProofRecordAsync(World.Member, await ProofRunAsync("4471", done), done, "PASSED");
        var rest = await ProofRunAsync("4472", partial, export);

        var served = ProofRow(await ProofReadAsync(Release), story);
        var today = await new TodayClient(Api, World.Member.Token).GetAsync(World.Project, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(served.Proof, Is.EqualTo(ProofState.TO_TEST));
            Assert.That((served.OpenRun?.RunId, served.OpenRun?.RunKey), Is.EqualTo(((Guid?)rest.Id, (string?)rest.Key)));
            Assert.That(
                today.All().Select(item => (item.IssueKey, item.CasesToRun, item.TestRunId)),
                Is.EqualTo(new[] { ((string?)story, (int?)2, (Guid?)rest.Id) }));
        });
    }

    [Test, Category("AC9")]
    public async Task Should_NameTheNewestRunOfEveryCase_When_AProvenStoryIsRunAgain()
    {
        var full = await ReleaseCaseCreateAsync("Refund a payment");
        var partial = await ReleaseCaseCreateAsync("Refund a part of a payment");
        var story = await VerdictDoneAsync("Refunds", Payments);
        await ReleaseCaseLinkAsync(story, full, partial);
        var first = await ProofRunAsync("4471", full, partial);
        await ProofRecordAsync(World.Member, first, full, "PASSED");
        await ProofRecordAsync(World.Member, first, partial, "PASSED");
        var again = await ProofRunAsync("4472", full, partial);
        var one = await ProofRunAsync("4473", full);
        await ReleaseCaseCreatedAtAsync(first, 1);
        await ReleaseCaseCreatedAtAsync(again, 2);
        await ReleaseCaseCreatedAtAsync(one, 3);

        var served = ProofRow(await ProofReadAsync(Release), story);
        var told = (await ProofOpenReleasesAsync()).Single(release => release.ReleaseId == Release).Issues.Single();

        Assert.Multiple(() =>
        {
            Assert.That(served.Proof, Is.EqualTo(ProofState.PROVEN));
            Assert.That(served.OpenRun?.RunId, Is.EqualTo(again.Id), "the newest run holding every linked case");
            Assert.That((told.CasesToRun, told.OpenRunId), Is.EqualTo((0, (Guid?)again.Id)), "what Work is told");
        });
    }

    [Test, Category("AC17")]
    public async Task Should_SayNothingIsTested_When_NoCountedIssueHasACountingResult()
    {
        var empty = await ProofReadAsync(Release);

        var unrun = await VerdictDoneAsync("Refunds", Payments);
        await VerdictDoneAsync("Copy tidy-up", Payments);
        await ReleaseCaseLinkAsync(unrun, await ReleaseCaseCreateAsync("Refund a payment"));
        var untested = await ProofReadAsync(Release);

        Assert.Multiple(() =>
        {
            Assert.That((empty.Verdict, empty.Totals.Issues), Is.EqualTo((ProofVerdict.NOT_TESTED, 0)));
            Assert.That(empty.Issues, Is.Empty);
            Assert.That(untested.Verdict, Is.EqualTo(ProofVerdict.NOT_TESTED));
            Assert.That(
                (untested.Totals.Issues, untested.Totals.ToTest, untested.Totals.NoCases, untested.Totals.Cases.NotRun),
                Is.EqualTo((2, 1, 1, 1)));
        });
    }

    [Test, Category("AC17"), Category("AC18")]
    public async Task Should_BeReadyUntilAnIssueIsBlocked_When_EveryIssueIsBuiltAndProvenOrWithoutACase()
    {
        var tested = await VerdictDoneAsync("Refunds", Payments);
        var bare = await TaskInAsync(Backend, "Copy tidy-up", Payments);
        var testCase = await ReleaseCaseCreateAsync("Refund a payment");
        await ReleaseCaseLinkAsync(tested, testCase);
        await ProofRecordAsync(World.Member, await ProofRunAsync("4471", testCase), testCase, "PASSED");

        var ready = await ProofReadAsync(Release);
        await Api.Issues(World.Member.Token).BlockAsync(bare, "Waiting for the bank", Cancellation);
        var blocked = await ProofReadAsync(Release);

        Assert.Multiple(() =>
        {
            Assert.That((ready.Verdict, ready.Totals.Blocked), Is.EqualTo((ProofVerdict.READY, 0)));
            Assert.That((blocked.Verdict, blocked.Totals.Blocked), Is.EqualTo((ProofVerdict.NOT_READY, 1)));
            Assert.That(ProofRow(blocked, bare).Blocked, Is.True);
        });
    }

    [Test, Category("AC18")]
    public async Task Should_NotCountAResultFromBeforeTheLastDone_When_AStoryIsDoneAgain()
    {
        var reopened = await VerdictDoneAsync("Refunds", Payments);
        var first = await ReleaseCaseCreateAsync("Refund a payment");
        await ReleaseCaseLinkAsync(reopened, first);
        await ProofRecordAsync(World.Member, await ProofRunAsync("4471", first), first, "PASSED");
        var before = await ProofReadAsync(Release);
        await ReleaseCaseLetTimePassAsync();
        await VerdictMoveAsync(reopened, IssueStatusRole.WORKING);
        await VerdictMoveAsync(reopened, IssueStatusRole.DONE);

        var after = await ProofReadAsync(Release);

        Assert.Multiple(() =>
        {
            Assert.That(ProofRow(before, reopened).Proof, Is.EqualTo(ProofState.PROVEN));
            Assert.That(ProofRow(after, reopened).Cases.Single().Outcome, Is.EqualTo(ReleaseCaseOutcome.STALE));
            Assert.That(ProofRow(after, reopened).Proof, Is.EqualTo(ProofState.TO_TEST));
            Assert.That(ProofRow(after, reopened).ReleaseState, Is.EqualTo(IssueReleaseState.IN));
            Assert.That(
                (after.Totals.Proven, after.Totals.Cases.Stale, after.Verdict),
                Is.EqualTo((0, 1, ProofVerdict.NOT_TESTED)));
        });
    }

    [Test, Category("AC17"), Category("AC22")]
    public async Task Should_AnswerForTheCutAndTheClosedRelease_When_TheReleaseMovesOn()
    {
        var shipped = await VerdictDoneAsync("Refunds", Payments);
        var testCase = await ReleaseCaseCreateAsync("Refund a payment");
        await ReleaseCaseLinkAsync(shipped, testCase);
        await ProofRecordAsync(World.Member, await ProofRunAsync("4471", testCase), testCase, "PASSED");
        await CutAsync(Release);

        var cut = await ProofReadAsync(Release);
        await MemberVerdicts.RecordAsync(Release, shipped, VerdictBodies.Passed(), Cancellation);
        var steps = new StepClient(Api, World.Member.Token);
        await steps.MarkAsync(Release, StepBodies.Step([]), Cancellation);
        await steps.SmokeAsync(Release, StepBodies.Smoke("PASS"), Cancellation);
        await steps.CloseAsync(Release, StepBodies.Step([]), Cancellation);
        var closed = await ProofReadAsync(Release);

        Assert.Multiple(() =>
        {
            Assert.That((cut.Status, cut.Verdict), Is.EqualTo((ReleaseStatus.CUT, ProofVerdict.READY)));
            Assert.That(ProofRow(cut, shipped).Proof, Is.EqualTo(ProofState.PROVEN));
            Assert.That((closed.Status, closed.Verdict), Is.EqualTo((ReleaseStatus.CLOSED, ProofVerdict.READY)));
            Assert.That(ProofRow(closed, shipped).Proof, Is.EqualTo(ProofState.PROVEN));
        });
    }

    [Test, Category("AC7")]
    public async Task Should_TellWorkWhatIsLeftToRunAndWhoRanIt_When_OpenReleasesAreAsked()
    {
        var passed = await ReleaseCaseCreateAsync("Refund a payment");
        var unrun = await ReleaseCaseCreateAsync("Refund a part of a payment");
        var held = await ReleaseCaseCreateAsync("Export payments");
        var broken = await ReleaseCaseCreateAsync("Pay by card");
        var unestimated = await ReleaseCaseCreateAsync("Pay with a saved card");
        var toTest = await VerdictDoneAsync("Refunds", Payments);
        var failing = await VerdictDoneAsync("Card payments", Payments);
        var bare = await FileAsync("Task", "Copy tidy-up", Payments);
        await TargetingAsync(bare, Backend);
        await Api.Issues(World.Manager.Token)
            .UpdateAsync(failing, new Harness.CaseBody().With("assigneeId", World.Member.Id), Cancellation);
        await Api.Issues(World.Manager.Token)
            .UpdateAsync(toTest, new Harness.CaseBody().With("summary", "Refunds show the card used"), Cancellation);
        await ReleaseCaseLinkAsync(toTest, passed, unrun, held);
        await ReleaseCaseLinkAsync(failing, broken, unestimated);
        await ProofEstimateAsync(passed, 500);
        await ProofEstimateAsync(unrun, 60);
        await ProofEstimateAsync(held, 30);
        await ProofEstimateAsync(unestimated, null);
        var whole = await ProofRunAsync("4471", passed, unrun, held, broken);
        await ProofRecordAsync(World.Member, whole, held, "BLOCKED");
        await ReleaseCaseLetTimePassAsync();
        await ProofRecordAsync(World.Manager, whole, passed, "PASSED");
        await ProofRecordAsync(World.Manager, whole, broken, "FAILED");
        var rest = await ProofRunAsync("4472", unrun, held);
        await ReleaseCaseCreatedAtAsync(whole, 1);
        await ReleaseCaseCreatedAtAsync(rest, 2);

        var doneAt = await ReleaseCaseDoneAtAsync(toTest);
        var open = await ProofOpenReleasesAsync();
        var served = ProofRow(await ProofReadAsync(Release), toTest);

        var backend = open.Single(release => release.ReleaseId == Release);
        var waiting = backend.Issues.Single(issue => issue.IssueKey == toTest);
        var wrong = backend.Issues.Single(issue => issue.IssueKey == failing);
        var untouched = backend.Issues.Single(issue => issue.IssueKey == bare);
        Assert.Multiple(() =>
        {
            Assert.That(open.Select(release => release.StackName), Is.EquivalentTo(new[] { "Main", "Backend" }));
            Assert.That(
                (backend.ProjectId, backend.Version, backend.TargetDate),
                Is.EqualTo((World.Project, "2.4.0", (DateOnly?)null)));
            Assert.That(backend.Issues.Select(issue => issue.IssueKey), Is.EqualTo(new[] { failing, toTest, bare }));
            Assert.That(
                (waiting.State, waiting.Built, waiting.CasesToRun, waiting.CasesFailed, waiting.EstimatedSec),
                Is.EqualTo((ProofStateOf.ToTest, true, 2, 0, (int?)90)));
            Assert.That(waiting.OpenRunId, Is.EqualTo(rest.Id), "the newest run holding every case to run");
            Assert.That(served.OpenRun?.RunId, Is.EqualTo(rest.Id), "the proof names the same run");
            Assert.That(waiting.RanBy, Is.EqualTo(new[] { World.Manager.Id, World.Member.Id }), "the latest first");
            Assert.That(waiting.FailedAt, Is.Null);
            Assert.That(waiting.DoneAt, Is.EqualTo(doneAt));
            Assert.That(
                (waiting.Title, wrong.Title, served.Title),
                Is.EqualTo(("Refunds show the card used", "Card payments", "Refunds")));
            Assert.That(
                (wrong.State, wrong.CasesToRun, wrong.CasesFailed, wrong.EstimatedSec, wrong.AssigneeId, wrong.FailedAt),
                Is.EqualTo((
                    ProofStateOf.Failing, 2, 1, (int?)null, (Guid?)World.Member.Id, (DateTimeOffset?)TargetNow)));
            Assert.That(
                (untouched.State, untouched.Built, untouched.CasesToRun, untouched.DoneAt, untouched.OpenRunId),
                Is.EqualTo((ProofStateOf.NoCases, false, 0, (DateTimeOffset?)null, (Guid?)null)));
            Assert.That(untouched.RanBy, Is.Empty);
        });
    }

    [Test, Category("AC27")]
    public async Task Should_AnswerAnAssistantAndNobodyWithoutTheProject_When_TheReleaseReadsAreAsked()
    {
        var assistant = ProofOf(World.MemberAssistant);
        var proof = await assistant.ProofRawAsync(Release, Cancellation);
        var changes = await assistant.ChangesRawAsync(Release, Cancellation);
        var otherOnly = await ReleaseCaseOtherProjectMemberAsync();
        var refused = new List<HttpStatusCode>();
        foreach (var (client, release) in new[]
                 {
                     (ProofOf(World.NoGrant), Release),
                     (ProofOf(World.Outsider), Release),
                     (ProofOf(otherOnly), Release),
                     (ProofOf(World.Member), Ids.NewId()),
                 })
        {
            refused.Add((await client.ProofRawAsync(release, Cancellation)).StatusCode);
            refused.Add((await client.ChangesRawAsync(release, Cancellation)).StatusCode);
        }

        var anonymous = new ProofClient(Api, string.Empty);
        var unsigned = (await anonymous.ProofRawAsync(Release, Cancellation)).StatusCode;
        var unsignedChanges = (await anonymous.ChangesRawAsync(Release, Cancellation)).StatusCode;

        Assert.Multiple(() =>
        {
            Assert.That(proof.StatusCode, Is.EqualTo(HttpStatusCode.OK), proof.Content);
            Assert.That(changes.StatusCode, Is.EqualTo(HttpStatusCode.OK), changes.Content);
            Assert.That(refused, Is.EqualTo(Enumerable.Repeat(HttpStatusCode.NotFound, 8)));
            Assert.That(
                new[] { unsigned, unsignedChanges }, Is.EqualTo(Enumerable.Repeat(HttpStatusCode.Unauthorized, 2)));
        });
    }
}
