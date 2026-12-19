using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Harness;

/// <summary>One run taken from its <c>202</c> to its end, through the endpoints (plan 030 Q3).</summary>
public sealed class ImportFlow(ImportClient imports, CancellationToken cancellationToken)
{
    /// <summary><c>Accepted</c> is the <c>202</c>'s body, <c>Finished</c> the report once the run left <c>RUNNING</c>.</summary>
    public async Task<(ImportRun Accepted, ImportRun Finished)> RunToTheEndAsync(ImportInput input)
    {
        var accepted = await imports.StartAsync(input, cancellationToken);
        return (accepted, await ImportRunPoller.AwaitTerminalAsync(imports, accepted.Id, cancellationToken));
    }

    /// <summary>The report of a run that must end <c>COMPLETED</c>.</summary>
    public async Task<ImportRun> CompletedAsync(ImportInput input)
    {
        var (_, report) = await RunToTheEndAsync(input);
        Assert.That(report.Status, Is.EqualTo(ImportRunStatus.COMPLETED), report.FailureReason);
        return report;
    }
}
