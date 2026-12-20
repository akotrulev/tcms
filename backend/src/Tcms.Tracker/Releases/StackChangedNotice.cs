using Microsoft.Extensions.Logging;
using Tcms.Tenancy;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The only consumer of <see cref="StackChanged"/> until the cut lands: it logs the delivery, so the event is claimed and no row
/// is parked <c>DEAD</c> for want of a handler. Idempotent by being a log line.
/// </summary>
internal sealed partial class StackChangedNotice(ILogger<StackChangedNotice> logger) : IOutboxHandler<StackChanged>
{
    public Task HandleAsync(OutboxMessage message, StackChanged payload, CancellationToken cancellationToken)
    {
        LogChanged(payload.StackId, payload.ProjectId, payload.Change);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Stack {StackId} of project {ProjectId} {Change}")]
    private partial void LogChanged(Guid stackId, Guid projectId, string change);
}
