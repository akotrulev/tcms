using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// Running an issue's cases from the release (spec <c>docs/specs/2026-12-20-test-cases-by-area-design.md</c>, AC11 and AC12;
/// cases <c>docs/test-cases/047-test-cases-by-area.md</c>, worked example W-7).
/// </summary>
public sealed class RunFromReleaseTests : ReleaseCaseTest
{
    [Test, Category("AC11"), Category("TP-028")]
    public async Task Should_OfferTheNewestUnfinishedRunHoldingEveryCase_When_RunsAreMadeForTheReleaseAndItsStack()
    {
        var refund = await ReleaseCaseCreateAsync("Refund a card payment in full");
        var partial = await ReleaseCaseCreateAsync("Partial refund leaves the remainder captured");
        var export = await ReleaseCaseCreateAsync("Export payments as CSV");
        var key = await VerdictDoneAsync("Staff refund list", Payments);
        await ReleaseCaseLinkAsync(key, refund, partial);
        await CutAsync(Release);
        var finished = await ReleaseCaseBackendRunAsync("A", refund, partial);
        await ReleaseCaseRecordAsync(finished, refund, "PASSED");
        await ReleaseCaseRecordAsync(finished, partial, "PASSED");
        await ReleaseCaseCompleteAsync(finished);
        var beforeAnyOpenRun = await MemberCases.CasesAsync(Release, key, Cancellation);
        var oneCaseOnly = await ReleaseCaseBackendRunAsync("B", refund);
        var held = (await VerdictRowAsync(key)).Cases.CaseIds;
        var made = await Api.Runs(World.Member.Token).CreateAsync(
            World.Project,
            RunBodies.OnCases($"{key} C", [.. held]).With("releaseVersion", "2.4.0").With("releaseStack", "Backend"),
            null,
            HttpStatusCode.Created,
            Cancellation);
        var madeRows = (await Api.Runs(World.Member.Token).GetAsync(World.Project, made.Id, HttpStatusCode.OK, Cancellation)).Executions;
        var older = new ReleaseCaseRun(made.Id, made.Key, madeRows.ToDictionary(row => row.CaseId, row => row.Id));
        var newer = await ReleaseCaseBackendRunAsync("D", refund, partial, export);
        var otherStack = await ReleaseCaseRunAsync("E", "2.4.0", "Frontend", refund, partial);
        await ReleaseCaseCreatedAtAsync(finished, 1);
        await ReleaseCaseCreatedAtAsync(oneCaseOnly, 2);
        await ReleaseCaseCreatedAtAsync(older, 3);
        await ReleaseCaseCreatedAtAsync(newer, 4);
        await ReleaseCaseCreatedAtAsync(otherStack, 5);

        var untouched = await MemberCases.CasesAsync(Release, key, Cancellation);
        await ReleaseCaseRecordAsync(newer, refund, "FAILED");
        await ReleaseCaseExecutedAsync(finished, refund, key, 1);
        await ReleaseCaseExecutedAsync(finished, partial, key, 1);
        await ReleaseCaseExecutedAsync(newer, refund, key, 2);
        var recorded = await MemberCases.CasesAsync(Release, key, Cancellation);
        await ReleaseCaseCompleteAsync(newer);
        var afterNewer = await MemberCases.CasesAsync(Release, key, Cancellation);
        await ReleaseCaseRecordAsync(older, partial, "PASSED");
        await ReleaseCaseCompleteAsync(older);
        var afterBoth = await MemberCases.CasesAsync(Release, key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.EquivalentTo(new[] { refund.Id, partial.Id }), "the release names the cases to run");
            Assert.That(made.ReleaseVersion, Is.EqualTo("2.4.0"));
            Assert.That(made.ReleaseStack, Is.EqualTo("Backend"));
            Assert.That(beforeAnyOpenRun.OpenRun, Is.Null, "a completed run is not offered");
            Assert.That(untouched.OpenRun?.RunId, Is.EqualTo(newer.Id), "the newest open run holding both");
            Assert.That(untouched.OpenRun?.RunKey, Is.EqualTo(newer.Key));
            Assert.That(
                untouched.Cases.Select(item => item.Outcome),
                Is.EqualTo(new[] { ReleaseCaseOutcome.PASSED, ReleaseCaseOutcome.PASSED }),
                "a new run with nothing recorded changes no outcome");
            Assert.That(untouched.Cases.Select(item => item.RunKey), Is.EqualTo(new[] { finished.Key, finished.Key }));
            Assert.That(
                recorded.Cases.Select(item => item.Outcome),
                Is.EqualTo(new[] { ReleaseCaseOutcome.FAILED, ReleaseCaseOutcome.PASSED }),
                "a result recorded in the new run counts");
            Assert.That(recorded.Cases.Select(item => item.RunKey), Is.EqualTo(new[] { newer.Key, finished.Key }));
            Assert.That(afterNewer.OpenRun?.RunId, Is.EqualTo(older.Id), "the next open run holding both");
            Assert.That(afterBoth.OpenRun, Is.Null, "what is left open lacks a case or is another stack's");
        });
    }

    [Test, Category("AC12"), Category("TP-029")]
    public async Task Should_RefuseARunNamingTheDraftsAndMakeItWithTheOverride_When_OnlyApprovedCasesMayRun()
    {
        var approved = await ReleaseCaseCreateAsync("Refund a card payment in full");
        var draft = await ReleaseCaseCreateAsync("Refund above 500.00 EUR needs a second approver");
        var flow = new RunFlow(Api, Seed, Cancellation);
        await flow.ApproveAsync(World.Manager.Token, World.Project, approved.Id);
        var key = await VerdictDoneAsync("Staff refund list", Payments);
        await ReleaseCaseLinkAsync(key, approved, draft);
        await CutAsync(Release);
        await flow.GateAsync(World.Manager.Token, World.Project, true);
        var read = await MemberCases.CasesAsync(Release, key, Cancellation);
        var held = (await VerdictRowAsync(key)).Cases.CaseIds;
        var body = RunBodies.OnCases($"{key} cases", [.. held]).With("releaseVersion", "2.4.0").With("releaseStack", "Backend");

        var refused = await Api.Runs(World.Member.Token).CreateRawAsync(World.Project, body, null, Cancellation);
        var afterRefusal = await MemberCases.CasesAsync(Release, key, Cancellation);
        var overridden = await Api.Runs(World.Member.Token).CreateAsync(
            World.Project, body.Copy().With("overrideApprovalGate", true), null, HttpStatusCode.Created, Cancellation);
        var executions = (await Api.Runs(World.Member.Token)
            .GetAsync(World.Project, overridden.Id, HttpStatusCode.OK, Cancellation)).Executions;
        var afterOverride = await MemberCases.CasesAsync(Release, key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                read.Cases.Select(item => item.LifecycleStatus),
                Is.EqualTo(new[] { LifecycleStatus.APPROVED, LifecycleStatus.DRAFT }),
                "the release says which case is not approved");
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
            Assert.That(
                ApiClient.Deserialize<Problem>(refused).Detail,
                Is.EqualTo($"This project only runs approved test cases. 1 of the 2 in this run is not approved: {draft.Key}."));
            Assert.That(afterRefusal.OpenRun, Is.Null, "the refusal made no run");
            Assert.That(overridden.ReleaseVersion, Is.EqualTo("2.4.0"));
            Assert.That(overridden.ReleaseStack, Is.EqualTo("Backend"));
            Assert.That(executions.Select(row => row.CaseId), Is.EquivalentTo(new[] { approved.Id, draft.Id }));
            Assert.That(afterOverride.OpenRun?.RunId, Is.EqualTo(overridden.Id));
        });
    }
}
