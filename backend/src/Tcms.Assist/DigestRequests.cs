using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Assist.Jobs;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Assist;

/// <summary>
/// A signed-in person asking for a project's digest (plan 049): reach, then the person, then the key, then the period, then
/// whether AI is on. The job runs on the asker's own key.
/// </summary>
internal sealed partial class DigestRequests(
    IProjectAccess access,
    ITokenContext token,
    IOptions<AssistOptions> options,
    IAiJobs jobs,
    TimeProvider time,
    ILogger<DigestRequests> logger)
{
    private const string Contribute = "project:contribute";

    /// <param name="userId">The asker.</param>
    /// <param name="projectId">The project asked about.</param>
    /// <param name="projectKey">Its key, or null when the asker's company has no such project.</param>
    /// <param name="since">The period: <c>1d</c>, <c>7d</c>, <c>30d</c>, or null for seven days.</param>
    /// <param name="cancellationToken">Cancels the reads and writes.</param>
    public async Task<DigestRequestOutcome> AskAsync(
        Guid userId, Guid projectId, string? projectKey, string? since, CancellationToken cancellationToken)
    {
        if (projectKey is null || !await access.CanViewAsync(userId, projectId, cancellationToken))
        {
            return new DigestRequestOutcome.Unreachable();
        }

        if (token.Token is not null)
        {
            return new DigestRequestOutcome.PersonRequired();
        }

        if (!await access.CanDoAsync(userId, projectId, Contribute, cancellationToken))
        {
            return new DigestRequestOutcome.Denied();
        }

        var now = time.GetUtcNow();
        if (PeriodStart(since, now) is not { } periodFrom)
        {
            return new DigestRequestOutcome.BadPeriod();
        }

        if (!options.Value.Enabled)
        {
            return new DigestRequestOutcome.AssistDisabled();
        }

        var jobId = await jobs.EnqueueAsync(
            WriteDigestJob.AskedRequestOf(projectId, projectKey, userId, periodFrom, now), cancellationToken);
        LogAsked(projectId, userId, jobId);
        return new DigestRequestOutcome.Queued(jobId);
    }

    /// <summary>00:00 UTC of the period's first day, today counted as one of its days; null for another spelling.</summary>
    private static DateTimeOffset? PeriodStart(string? since, DateTimeOffset now)
    {
        int? days = since switch
        {
            "1d" => 1,
            null or "7d" => 7,
            "30d" => 30,
            _ => null,
        };
        return days is { } count ? new DateTimeOffset(now.UtcDateTime.Date.AddDays(1 - count), TimeSpan.Zero) : null;
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "A digest of project {ProjectId} was asked by user {UserId}: AI job {JobId}")]
    private partial void LogAsked(Guid projectId, Guid userId, Guid jobId);
}
