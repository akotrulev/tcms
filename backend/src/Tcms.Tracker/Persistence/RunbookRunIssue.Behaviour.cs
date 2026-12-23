using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Runs;

namespace Tcms.Tracker.Persistence;

/// <summary>One row per issue a run reports on, written when it is finished and never changed.</summary>
public sealed partial class RunbookRunIssue
{
    /// <param name="checkId">The verdict finishing recorded for the issue, or null when it recorded none.</param>
    internal static RunbookRunIssue Of(
        Guid id, Guid companyId, Guid runId, Guid issueId, IssueOutcome outcome, RunWaitingReason? waiting, Guid? checkId) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            RunId = runId,
            IssueId = issueId,
            Result = outcome.Result.ToString(),
            Checked = outcome.Checked?.ToString(),
            Note = outcome.Note,
            NotRun = RunColumns.ToJson(outcome.NotRun),
            Waiting = waiting?.ToString(),
            CheckId = checkId,
        };
}
