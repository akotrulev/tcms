using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Tenancy;

namespace Tcms.Assist;

/// <summary>Queues a sorting run for a project whose issues wait. With AI off nothing is queued.</summary>
internal sealed partial class SortRequestedHandler(
    IAiJobs jobs, IOptions<AssistOptions> options, ILogger<SortRequestedHandler> logger) : IOutboxHandler<SortingSignal>
{
    public async Task HandleAsync(OutboxMessage message, SortingSignal payload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (!options.Value.Enabled)
        {
            LogOff(payload.ProjectId);
            return;
        }

        var jobId = await jobs.EnqueueAsync(
            new AiJobRequest(payload.ProjectId, SortIssuesKind.KindName, null, true, SortIssuesKind.DedupeKey),
            cancellationToken);
        LogQueued(jobId, payload.ProjectId);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "AI is off; no sorting job for project {ProjectId}.")]
    private partial void LogOff(Guid projectId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Sorting job {JobId} is open for project {ProjectId}.")]
    private partial void LogQueued(Guid jobId, Guid projectId);
}
