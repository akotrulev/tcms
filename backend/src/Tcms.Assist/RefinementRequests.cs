using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Assist.Jobs;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Assist;

/// <summary>
/// Asking for a refinement proposal (plan 048): who may, about which issue, and the job that is stored for them. The job
/// runs on the asker's own key, so only a signed-in person asks.
/// </summary>
internal sealed partial class RefinementRequests(
    IProjectAccess access,
    ITokenContext token,
    IOptions<AssistOptions> options,
    IAiJobs jobs,
    ILogger<RefinementRequests> logger)
{
    public const int MaxNote = 1_000;

    private const string Contribute = "project:contribute";

    /// <param name="userId">The asker.</param>
    /// <param name="issue">What the key names in the asker's company, or null.</param>
    /// <param name="note">What the asker wants of this proposal, or null.</param>
    /// <param name="cancellationToken">Cancels the reads and writes.</param>
    public async Task<IResult> AskAsync(Guid userId, RefinableIssue? issue, string? note, CancellationToken cancellationToken)
    {
        if (issue is null || !await access.CanViewAsync(userId, issue.ProjectId, cancellationToken))
        {
            return Results.NotFound();
        }

        if (token.Token is not null)
        {
            return ProblemResults.PersonRequired();
        }

        if (!await access.CanDoAsync(userId, issue.ProjectId, Contribute, cancellationToken))
        {
            return ProblemResults.Forbidden("You do not have permission to ask for a proposal on this project.");
        }

        if (Refusal(issue) is { } blocked)
        {
            return blocked;
        }

        var wanted = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (wanted?.Length > MaxNote)
        {
            return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["note"] = [$"Keep the note to {MaxNote} characters or fewer."],
            });
        }

        if (!options.Value.Enabled)
        {
            return ProblemResults.AssistDisabled();
        }

        var jobId = await jobs.EnqueueAsync(
            RefineStoryJob.RequestOf(issue.ProjectId, issue.Id, issue.Key, userId, wanted), cancellationToken);
        LogAsked(logger, issue.Id, userId, jobId);
        return Results.Accepted((string?)null, new RefinementRequest(jobId));
    }

    /// <summary>Why nothing can be asked about the issue: the first that applies, or null.</summary>
    private static ProblemResult? Refusal(RefinableIssue issue)
    {
        if (!issue.NeedsRefinement)
        {
            return ProblemResults.NotRefinable($"{issue.Key} is of a type that is not refined. Ask on an epic or a story.");
        }

        if (issue.Done)
        {
            return ProblemResults.IssueDone($"{issue.Key} is done, so nothing new is proposed for it.");
        }

        return issue.ReleaseStatus is "CUT" or "CLOSED"
            ? ProblemResults.ReleaseFrozen(
                $"{issue.Key} is in release {issue.ReleaseVersion}, which is {(issue.ReleaseStatus == "CUT" ? "cut" : "closed")}, "
                + "so nothing new is proposed for it.")
            : null;
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "A refinement proposal for issue {IssueId} was asked by user {UserId}: job {JobId}")]
    private static partial void LogAsked(ILogger logger, Guid issueId, Guid userId, Guid jobId);
}
