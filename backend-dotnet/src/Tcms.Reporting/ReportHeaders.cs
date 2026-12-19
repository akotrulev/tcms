using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Tcms.Project;
using Tcms.Reporting.Persistence;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Reporting;

/// <summary>
/// Builds a job's <see cref="ReportHeader"/> — the Java <c>ReportHeaders</c>. It runs in the job's company scope. No lookup
/// can fail a report: what cannot be read prints as missing.
/// </summary>
internal sealed class ReportHeaders(TcmsDbContext db, IPeopleDirectory people, ReportComputations computations)
{
    /// <param name="job">The job being run.</param>
    /// <param name="parameters">The job's parameters, printed as they were sent and not as the report understood them.</param>
    /// <param name="generatedAt">When the document was assembled.</param>
    /// <param name="watermark">When the data behind the numbers was last brought up to date.</param>
    /// <param name="cancellationToken">Cancels the reads.</param>
    public async Task<ReportHeader> OfAsync(
        ReportJob job,
        ReportParameters parameters,
        DateTimeOffset generatedAt,
        DateTimeOffset watermark,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(parameters);
        var computation = computations.Find(job.Type);
        var companyName = await db.Set<Company>().AsNoTracking()
            .Where(company => company.Id == job.CompanyId)
            .Select(company => company.DisplayName)
            .SingleOrDefaultAsync(cancellationToken);
        var project = await db.Set<ProjectEntity>().AsNoTracking()
            .Where(candidate => candidate.Id == job.ProjectId)
            .Select(candidate => candidate.Key + " — " + candidate.Name)
            .SingleOrDefaultAsync(cancellationToken) ?? "A project that can no longer be read";
        var selection = parameters.Entries();

        return new ReportHeader(
            job.Type,
            computation?.Description ?? "This report type is no longer installed on this server.",
            companyName ?? "—",
            project,
            $"This report covers {project} in full and no other project. A project grant is "
                + "all-or-nothing, so a reader with access to this project sees the same numbers as "
                + "any other; cross-project reports are not available in this version.",
            await RequesterAsync(job.CompanyId, job.RequestedBy, cancellationToken),
            Stamp(generatedAt),
            FreshnessNote(computation?.Freshness, watermark),
            selection.Count > 0 ? selection : [new("Selection", "None — this report was asked for with no parameters")]);
    }

    /// <summary>The one header line that differs per report type: live records, or a projection and when it was refreshed.</summary>
    internal static string FreshnessNote(DataFreshness? freshness, DateTimeOffset watermark) =>
        freshness switch
        {
            DataFreshness.Live => $"Live — computed directly from this project's records as at {Stamp(watermark)}.",
            DataFreshness.Projected => $"As of {Stamp(watermark)} — computed from the execution fact projection, which was "
                + "refreshed at that instant, immediately before this report was produced.",
            _ => "Unknown — this report type is no longer installed on this server.",
        };

    private async Task<string> RequesterAsync(Guid companyId, Guid? requestedBy, CancellationToken cancellationToken)
    {
        if (requestedBy is not { } userId)
        {
            return "—";
        }

        var names = await people.ResolveAsync(companyId, [userId], cancellationToken);
        return names.TryGetValue(userId, out var person) ? person.DisplayName : "Former member";
    }

    private static string Stamp(DateTimeOffset instant) =>
        instant.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);
}
