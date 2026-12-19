using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using ImportRunRow = Tcms.Tracker.Persistence.ImportRun;

namespace Tcms.Tracker.Imports;

/// <summary>The Java <c>ImportRunRepository</c>'s queries. None takes a company: the named filter and RLS do.</summary>
internal static class ImportQueries
{
    /// <summary>
    /// Whether a completed run already brought this source project into this one: the preview's blocker and the run's refusal
    /// ask this one question.
    /// </summary>
    public static Task<bool> AlreadyImportedAsync(
        this TcmsDbContext db,
        Guid projectId,
        ImportConnection connection,
        string sourceProjectKey,
        CancellationToken cancellationToken)
    {
        var provider = connection.Provider.ToString();
        var siteUrl = connection.SiteUrl;
        return db.Set<ImportRunRow>().AnyAsync(
            run => run.ProjectId == projectId
                && run.Provider == provider
                && run.SiteUrl == siteUrl
                && run.SourceProjectKey == sourceProjectKey
                && run.Status == ImportRunRow.Completed,
            cancellationToken);
    }

    /// <summary>
    /// <c>FAILED</c> with <paramref name="reason"/>, only for a row still <c>RUNNING</c>: a run that finished between the
    /// reaper's read and its write keeps its end.
    /// </summary>
    /// <returns>Whether a row was failed.</returns>
    public static async Task<bool> FailRunAsync(
        this TcmsDbContext db, Guid runId, string reason, DateTimeOffset now, CancellationToken cancellationToken)
    {
        DateTime? finishedAt = now.UtcDateTime;
        return await db.Set<ImportRunRow>()
            .Where(run => run.Id == runId && run.Status == ImportRunRow.Running)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(run => run.Status, ImportRunRow.Failed)
                    .SetProperty(run => run.FailureReason, reason)
                    .SetProperty(run => run.FinishedAt, finishedAt),
                cancellationToken) == 1;
    }
}
