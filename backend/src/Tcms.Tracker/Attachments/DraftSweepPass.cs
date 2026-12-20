using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Jobs;

namespace Tcms.Tracker.Attachments;

/// <summary>
/// <c>attachment</c> is under <c>FORCE ROW LEVEL SECURITY</c>, so one query for every expired draft would read none: each
/// company is swept in a scope of its own.
/// </summary>
internal sealed class DraftSweepPass(CompanyJobScope jobs) : IDraftSweepPass
{
    public Task RunAsync(CancellationToken cancellationToken) =>
        jobs.ForEachCompanyAsync(
            (services, token) => services.GetRequiredService<IssueFiles>().SweepDraftsAsync(token), cancellationToken);
}
