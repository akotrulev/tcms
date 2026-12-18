using System.Net;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Creates runs and records verdicts through the real endpoints, so the statistics and history reads are checked against the
/// writer and not against rows nobody else writes (plan 028 Q4).
/// </summary>
public sealed class ResultFlow(ApiClient api, RunProbe probe, CancellationToken cancellationToken)
{
    public async Task<Guid> RunAsync(string lead, Guid projectId, CaseBody body) =>
        (await api.Runs(lead).CreateAsync(projectId, body, null, HttpStatusCode.Created, cancellationToken)).Id;

    /// <summary>The first verdict of the run's execution of <paramref name="caseId"/>: <paramref name="kind"/>'s status of the project.</summary>
    public async Task<TestExecution> RecordAsync(string engineer, Guid companyId, Guid projectId, Guid runId, Guid caseId, string kind)
    {
        var execution = await probe.ExecutionIdAsync(companyId, runId, caseId, cancellationToken);
        var status = await probe.StatusIdAsync(companyId, projectId, kind, cancellationToken);
        return await api.Runs(engineer).RecordAsync(
            projectId, runId, execution, ResultBodies.Verdict(status), "0", HttpStatusCode.OK, cancellationToken);
    }
}
