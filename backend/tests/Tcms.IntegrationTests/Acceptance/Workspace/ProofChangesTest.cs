using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Home;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Workspace;

/// <summary>A case of Alpha as a test names it.</summary>
public sealed record ProofCaseRef(Guid Id, string Key, string Title);

/// <summary>A run of the stack's release and its executions by case.</summary>
public sealed record ProofRunRef(Guid Id, IReadOnlyDictionary<Guid, Guid> Executions);

/// <summary>
/// The base of the changes tests (plan 051): plan 049's <see cref="ActivityTest"/>, whose host has a clock the test moves
/// forward from 2026-12-16 09:00 UTC, so history and results carry the instant each was made at. Milo does the work.
/// </summary>
public abstract class ProofChangesTest : ActivityTest
{
    private Guid? suite;

    protected async Task<string> ProofMiloAsync() => await AsAsync(World.Milo);

    protected async Task<ReleaseChanges> ProofChangesAsync(Guid releaseId) =>
        await new ProofClient(Ai, await ProofMiloAsync()).ChangesAsync(releaseId, Cancellation);

    /// <summary>The issue gets the stack and targets its open release, as Milo.</summary>
    protected async Task ProofTargetAsync(string key, ActivityStack stack)
    {
        ArgumentNullException.ThrowIfNull(stack);
        await Ai.Issues(await ProofMiloAsync()).UpdateAsync(
            key, new CaseBody().With("stackId", stack.Stack).With("release", "TARGET"), Cancellation);
    }

    protected async Task<ProofCaseRef> ProofCaseAsync(string title)
    {
        suite ??= await Seed.SuiteAsync(World.Company, World.Alpha, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), Cancellation);
        var created = await Ai.Cases(await AsAsync(World.Mara)).CreateJsonAsync(
            World.Alpha, CaseBody.NewCase(title, suite.Value), null, HttpStatusCode.Created, Cancellation);
        return new ProofCaseRef(created.Id, created.Key, title);
    }

    protected async Task ProofLinkAsync(string key, params ProofCaseRef[] cases)
    {
        var response = await Ai.Issues(await ProofMiloAsync())
            .ReplaceTestCasesRawAsync(key, cases.Select(item => item.Id).ToList(), Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    /// <summary>A run of the version of stack <c>Web</c>.</summary>
    protected async Task<ProofRunRef> ProofRunAsync(string name, params ProofCaseRef[] cases)
    {
        var runs = Ai.Runs(await ProofMiloAsync());
        var body = RunBodies.OnCases(name, cases.Select(item => item.Id).ToArray())
            .With("releaseVersion", "2.4.0")
            .With("releaseStack", "Web");
        var run = await runs.CreateAsync(World.Alpha, body, null, HttpStatusCode.Created, Cancellation);
        var detail = await runs.GetAsync(World.Alpha, run.Id, HttpStatusCode.OK, Cancellation);
        return new ProofRunRef(run.Id, detail.Executions.ToDictionary(row => row.CaseId, row => row.Id));
    }

    protected async Task ProofRecordAsync(ProofRunRef run, ProofCaseRef testCase, string kind)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(testCase);
        var status = await RunRows.StatusIdAsync(World.Company, World.Alpha, kind, Cancellation);
        await Ai.Runs(await ProofMiloAsync()).RecordAsync(
            World.Alpha, run.Id, run.Executions[testCase.Id], ResultBodies.Verdict(status), null, HttpStatusCode.OK, Cancellation);
    }

    protected async Task ProofBlockAsync(string key) =>
        await Ai.Issues(await ProofMiloAsync()).BlockAsync(key, "Waiting for the bank", Cancellation);

    protected async Task ProofUnblockAsync(string key) =>
        await Ai.Issues(await ProofMiloAsync()).UnblockAsync(key, Cancellation);
}
