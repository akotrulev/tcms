using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ImportRunRow = Tcms.Tracker.Persistence.ImportRun;

namespace Tcms.Tracker.Imports;

/// <summary>
/// The Java <c>ImportReaper#reapOpenCompany</c>. A run lives in memory with a credential written nowhere, so a restart cannot
/// resume it: without this its row stays <c>RUNNING</c> and a client watches it for ever. It does not retry, and could not.
/// Each stranded run is failed by its own statement.
/// </summary>
internal sealed partial class ImportReaper(
    TcmsDbContext db,
    ICompanyContext companyContext,
    IOptions<ImportSettings> settings,
    TimeProvider time,
    ILogger<ImportReaper> logger) : IImportReaper
{
    private const string Abandoned =
        "The server restarted or lost its connection to the source while this import was running. "
        + "Nothing was written — the project is unchanged.";

    public async Task<int> ReapOpenCompanyAsync(CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.ImportReapSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyContext.CompanyId);
        var now = time.GetUtcNow();
        var cutoff = (now - settings.Value.RunTimeout).UtcDateTime;
        var stranded = await db.Set<ImportRunRow>().AsNoTracking()
            .Where(run => run.Status == ImportRunRow.Running && run.StartedAt < cutoff)
            .OrderBy(run => run.StartedAt).ThenBy(run => run.Id)
            .Select(run => new { run.Id, run.Provider })
            .ToListAsync(cancellationToken);
        var reaped = 0;
        foreach (var run in stranded)
        {
            if (await db.FailRunAsync(run.Id, Abandoned, now, cancellationToken))
            {
                LogAbandoned(run.Id, cutoff);
                TrackerTelemetry.RunEnded(
                    TrackerTelemetry.ProviderName(Enum.Parse<ImportProvider>(run.Provider)), TrackerTelemetry.AbandonedOutcome);
                reaped++;
            }
        }

        activity?.SetTag(TrackerTelemetry.RowsTag, reaped);
        return reaped;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Import run {RunId} started before {Cutoff} and was still RUNNING; failed")]
    private partial void LogAbandoned(Guid runId, DateTime cutoff);
}
