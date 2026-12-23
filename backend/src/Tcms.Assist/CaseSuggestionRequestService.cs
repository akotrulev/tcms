using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Assist.Jobs;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Assist;

/// <summary>
/// A signed-in person asking for case suggestions on an issue (plan 047): reach, then the person, then the key, then whether
/// AI is on. A token is told that only a person asks, whatever keys it holds.
/// </summary>
internal sealed partial class CaseSuggestionRequestService(
    IProjectAccess access,
    ITokenContext token,
    IOptions<AssistOptions> options,
    IAiJobs jobs,
    ILogger<CaseSuggestionRequestService> logger)
{
    private const string Contribute = "project:contribute";

    public async Task<CaseSuggestionRequestOutcome> RequestAsync(
        Guid userId, CaseSuggestionIssue issue, CancellationToken cancellationToken)
    {
        if (!await access.CanViewAsync(userId, issue.ProjectId, cancellationToken))
        {
            return new CaseSuggestionRequestOutcome.Unreachable();
        }

        if (token.Token is not null)
        {
            return new CaseSuggestionRequestOutcome.PersonRequired();
        }

        if (!await access.CanDoAsync(userId, issue.ProjectId, Contribute, cancellationToken))
        {
            return new CaseSuggestionRequestOutcome.Denied();
        }

        if (!options.Value.Enabled)
        {
            return new CaseSuggestionRequestOutcome.AssistDisabled();
        }

        var jobId = await jobs.EnqueueAsync(SuggestCasesJob.RequestOf(issue, userId), cancellationToken);
        LogRequested(jobId, issue.Id, issue.ProjectId, userId);
        return new CaseSuggestionRequestOutcome.Queued(jobId);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Case suggestions asked for on issue {IssueId} of project {ProjectId} by user {UserId}: AI job {JobId}")]
    private partial void LogRequested(Guid jobId, Guid issueId, Guid projectId, Guid userId);
}
