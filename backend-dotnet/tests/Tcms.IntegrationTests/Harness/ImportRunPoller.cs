using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Polls <c>GET /imports/{importRunId}</c> until the run leaves <c>RUNNING</c> — what a client does with the <c>202</c>, never a
/// reach into the runner — with the Java <c>awaitTerminal</c>'s 20-second deadline.
/// </summary>
public static class ImportRunPoller
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(20);

    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(50);

    /// <returns>The terminal report.</returns>
    public static async Task<ImportRun> AwaitTerminalAsync(ImportClient imports, Guid runId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(imports);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Deadline);
        using var tick = new PeriodicTimer(Poll);
        var last = await imports.ReportAsync(runId, cancellationToken);
        try
        {
            while (last.Status == ImportRunStatus.RUNNING)
            {
                await tick.WaitForNextTickAsync(deadline.Token);
                last = await imports.ReportAsync(runId, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AssertionException($"The run {runId} never left RUNNING within {Deadline}; last report: {last}");
        }

        return last;
    }
}
