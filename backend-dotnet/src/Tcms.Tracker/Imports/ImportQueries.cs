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
}
