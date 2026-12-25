using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.CaseMapping;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Acceptance.Workspace;

/// <summary>
/// The base of the proof tests (plan 051): plan 047's <see cref="ReleaseCaseTest"/> world (stack <c>Backend</c> with its
/// open release <c>2.4.0</c>). The harness clock stands still at 2026-12-16 09:00 UTC.
/// </summary>
public abstract class ProofTest : ReleaseCaseTest
{
    protected ProofClient ProofOf(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new ProofClient(Api, actor.Token);
    }

    protected Task<ReleaseProof> ProofReadAsync(Guid releaseId) => ProofOf(World.Member).ProofAsync(releaseId, Cancellation);

    protected static ProofIssue ProofRow(ReleaseProof proof, string key)
    {
        ArgumentNullException.ThrowIfNull(proof);
        return proof.Issues.Single(issue => issue.Key == key);
    }

    /// <summary>A run of release <c>2.4.0</c> of stack <c>Backend</c> made against <paramref name="build"/>.</summary>
    protected async Task<ReleaseCaseRun> ProofRunAsync(string build, params ReleaseCaseRef[] cases)
    {
        var body = RunBodies.OnCases($"Build {build}", cases.Select(item => item.Id).ToArray())
            .With("releaseVersion", "2.4.0")
            .With("releaseStack", "Backend")
            .With("buildNumber", build);
        var run = await Api.Runs(World.Member.Token).CreateAsync(World.Project, body, null, HttpStatusCode.Created, Cancellation);
        var detail = await Api.Runs(World.Member.Token).GetAsync(World.Project, run.Id, HttpStatusCode.OK, Cancellation);
        return new ReleaseCaseRun(run.Id, run.Key, detail.Executions.ToDictionary(row => row.CaseId, row => row.Id));
    }

    protected async Task ProofRecordAsync(StackActor actor, ReleaseCaseRun run, ReleaseCaseRef testCase, string kind)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(testCase);
        var status = await RunRows.StatusIdAsync(World.Company, World.Project, kind, Cancellation);
        await Api.Runs(actor.Token).RecordAsync(
            World.Project, run.Id, run.Executions[testCase.Id], ResultBodies.Verdict(status), null, HttpStatusCode.OK, Cancellation);
    }

    /// <summary>The case's estimate; the harness files every case with one, so a null takes it away.</summary>
    protected Task ProofEstimateAsync(ReleaseCaseRef testCase, int? seconds)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        return SqlAsync(
            "UPDATE test_case SET estimated_duration_sec = CAST(@seconds AS integer) WHERE id = @id",
            ("seconds", (object?)seconds ?? DBNull.Value),
            ("id", testCase.Id));
    }

    /// <summary>What <c>Tcms.Work</c> is told of the open releases, asked the way it asks: in the company's scope.</summary>
    protected async Task<IReadOnlyList<OpenReleaseProof>> ProofOpenReleasesAsync()
    {
        await using var scope = Suite.App.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(World.Company);
        return await scope.ServiceProvider.GetRequiredService<IReleaseProofs>()
            .ForOpenReleasesAsync([World.Project], Cancellation);
    }
}
