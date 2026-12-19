using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Jobs;

namespace Tcms.Tracker.Imports;

/// <summary>
/// The company loop of the Java <c>ImportReaper#failStuckRuns</c>: <c>import_run</c> is under <c>FORCE ROW LEVEL
/// SECURITY</c>, so one query for every stuck run would read none.
/// </summary>
internal sealed class ImportReapPass(CompanyJobScope jobs) : IImportReapPass
{
    public Task RunAsync(CancellationToken cancellationToken) =>
        jobs.ForEachCompanyAsync(
            (services, token) => services.GetRequiredService<IImportReaper>().ReapOpenCompanyAsync(token), cancellationToken);
}
