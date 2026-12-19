using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The four cases the run and clone classes author: A in Refunds and tagged <c>refunds</c>, B in Spare, one in Mobile, one of Umbra's.</summary>
public sealed record RunCases(Guid CaseA, Guid CaseB, Guid MobileCase, Guid UmbraCase);

/// <summary>The bulk class's runs: the open twelve-row one with its rows in the run's own order, and an aborted one-row one.</summary>
public sealed record BulkRuns(Guid Run, IReadOnlyList<Guid> Rows, Guid ClosedRun, Guid FrozenExecution);

/// <summary>
/// The arrangements the run classes make through the real endpoints (plan 028 Q2) — cases, plans, approval, the gate setting and
/// source runs — so no fixture decides what an approved case or a materialised run looks like. Every step asserts the answer the
/// test depends on.
/// </summary>
public sealed class RunFlow(ApiClient api, Seed seed, CancellationToken cancellationToken)
{
    public async Task<RunCases> CasesAsync(RunWorld world, string lead, string outsider)
    {
        ArgumentNullException.ThrowIfNull(world);
        var cases = new PlanFlow(api, cancellationToken);
        var caseA = await cases.CaseAsync(lead, world.People.Banking, world.Suites.Refunds, "Refund the whole captured amount");
        var caseB = await cases.CaseAsync(lead, world.People.Banking, world.Suites.Spare, "Partial refund rounds correctly");
        await seed.CaseTagAsync(world.People.Acme, caseA, "refunds", cancellationToken);
        var mobile = await cases.CaseAsync(lead, world.People.Mobile, world.Suites.Mobile, "Mobile login");
        var umbra = await cases.CaseAsync(outsider, world.People.UmbraBanking, world.Suites.Umbra, "Umbra's own");
        return new RunCases(caseA, caseB, mobile, umbra);
    }

    /// <summary>The plan <c>Release 4.3</c>: the Payments suite (which claims case A by tag) and case B by name.</summary>
    public Task<Guid> ReleasePlanAsync(string lead, RunWorld world, RunCases cases)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(cases);
        return new PlanFlow(api, cancellationToken)
            .PlanAsync(lead, world.People.Banking, "Release 4.3", [world.Suites.Payments], [cases.CaseB]);
    }

    public Task<TestRun> RunAsync(string token, Guid projectId, CaseBody body) =>
        api.Runs(token).CreateAsync(projectId, body, null, HttpStatusCode.Created, cancellationToken);

    /// <summary>The case rewritten through <c>PATCH</c>, so a genuine version 2 exists with a different title.</summary>
    public async Task EditToVersionTwoAsync(string lead, Guid projectId, Guid suiteId, Guid caseId)
    {
        var edited = await api.Cases(lead).UpdateJsonAsync(
            projectId,
            caseId,
            CaseBody.NewCase("Rewritten before the run", suiteId).With("changeComment", "Rewritten"),
            null,
            HttpStatusCode.OK,
            cancellationToken);
        Assert.That(edited.CurrentVersionNo, Is.EqualTo(2), "the fixture needs a genuine second version");
    }

    /// <summary>The cases walked <c>IN_REVIEW</c> then <c>APPROVED</c> through the bulk endpoint: the ladder has no short cut.</summary>
    public async Task ApproveAsync(string lead, Guid projectId, params Guid[] caseIds)
    {
        var cases = api.Cases(lead);
        await cases.BulkJsonAsync(projectId, BulkBodies.SetStatus("IN_REVIEW", caseIds), HttpStatusCode.OK, cancellationToken);
        await cases.BulkJsonAsync(projectId, BulkBodies.SetStatus("APPROVED", caseIds), HttpStatusCode.OK, cancellationToken);
    }

    /// <summary>The project's <c>requireApprovedCaseForRun</c>, set through the settings endpoint with every peer opt-in off.</summary>
    public Task GateAsync(string lead, Guid projectId, bool requireApprovedCaseForRun) =>
        api.Projects(lead).UpdateSettingsAsync(
            projectId,
            new ReviewSettingsDto { RequireApprovedCaseForRun = requireApprovedCaseForRun },
            HttpStatusCode.OK,
            cancellationToken);

    /// <summary>The run's executions as its detail lists them.</summary>
    public async Task<IReadOnlyList<TestExecutionSummary>> ExecutionsAsync(string token, Guid projectId, Guid runId) =>
        (await api.Runs(token).GetAsync(projectId, runId, HttpStatusCode.OK, cancellationToken)).Executions;

    /// <summary>The first execution of the run, read on its own, which is where the pinned version's text is served.</summary>
    public async Task<TestExecution> FirstExecutionAsync(string token, Guid projectId, Guid runId)
    {
        var rows = await ExecutionsAsync(token, projectId, runId);
        return await api.Runs(token).ExecutionAsync(projectId, runId, rows[0].Id, HttpStatusCode.OK, cancellationToken);
    }

    /// <summary>
    /// Twelve cases, a run over all of them on release 4.3, and a second run over the first case that is then aborted — the
    /// only ending a run with no result has.
    /// </summary>
    public async Task<BulkRuns> BulkRunsAsync(string lead, BulkAssignWorld world, IReadOnlyList<Guid> caseIds, Guid configurationId)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(caseIds);
        var run = await RunAsync(lead, world.Atlas, Selection("Regression", caseIds, configurationId));
        var finished = await RunAsync(lead, world.Atlas, Selection("Finished", [caseIds[0]], configurationId));
        var rows = await ExecutionsAsync(lead, world.Atlas, run.Id);
        var frozen = await ExecutionsAsync(lead, world.Atlas, finished.Id);
        await api.Runs(lead).SetStatusAsync(world.Atlas, finished.Id, RunBodies.Status("ABORTED"), HttpStatusCode.OK, cancellationToken);
        return new BulkRuns(run.Id, rows.Select(row => row.Id).ToList(), finished.Id, frozen[0].Id);
    }

    /// <summary>The cases <c>Case 1</c> to <c>Case <paramref name="count"/></c> of the bulk class, in the order written.</summary>
    public async Task<IReadOnlyList<Guid>> NumberedCasesAsync(string lead, BulkAssignWorld world, int count)
    {
        ArgumentNullException.ThrowIfNull(world);
        var cases = new PlanFlow(api, cancellationToken);
        var ids = new List<Guid>(count);
        foreach (var number in Enumerable.Range(1, count))
        {
            ids.Add(await cases.CaseAsync(lead, world.Atlas, world.Payments, $"Case {number}"));
        }

        return ids;
    }

    private static CaseBody Selection(string name, IReadOnlyList<Guid> caseIds, Guid configurationId) =>
        RunBodies.FromPlan(name, null)
            .With("configurationId", configurationId)
            .With("releaseVersion", "4.3")
            .With("caseIds", caseIds);
}
