using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Tenancy;

namespace Tcms.Assist.Jobs;

/// <summary>
/// Queues one writing job per part asked for. With AI off nothing is queued. A repeated delivery finds the open jobs and adds
/// none.
/// </summary>
internal sealed partial class WritePackRequestedHandler(
    IAiJobs jobs, IOptions<AssistOptions> options, ILogger<WritePackRequestedHandler> logger)
    : IOutboxHandler<PackWriteRequested>
{
    public async Task HandleAsync(OutboxMessage message, PackWriteRequested payload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (!options.Value.Enabled)
        {
            LogOff(payload.ReleaseId);
            return;
        }

        foreach (var part in payload.Parts)
        {
            var jobId = await jobs.EnqueueAsync(WritePackJob.RequestOf(payload, part), cancellationToken);
            LogQueued(jobId, payload.ReleaseId, part.Part);
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "AI is off; no writing job for release {ReleaseId}.")]
    private partial void LogOff(Guid releaseId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Writing job {JobId} is open for release {ReleaseId}, part {Part}.")]
    private partial void LogQueued(Guid jobId, Guid releaseId, int part);
}
