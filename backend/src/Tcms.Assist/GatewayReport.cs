using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Assist.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Jobs;
using Tcms.Tenancy.Persistence;

namespace Tcms.Assist;

/// <summary>Finds a report's company from its lease, never from the body, and applies it there.</summary>
internal sealed class GatewayReport(ChildScopes scopes, CompanyJobScope companies)
{
    public async Task<AiReportOutcome> RecordAsync(Guid leaseId, AiRunReport report, CancellationToken cancellationToken)
    {
        using var activity = AssistTelemetry.Source.StartActivity(AssistTelemetry.ResultSpan);
        var companyId = await scopes.InInstanceAsync(services => services.GetRequiredService<TcmsDbContext>()
            .Set<AiJobLease>()
            .Where(lease => lease.LeaseId == leaseId)
            .Select(lease => (Guid?)lease.CompanyId)
            .SingleOrDefaultAsync(cancellationToken));
        if (companyId is not { } company)
        {
            return AiReportOutcome.UnknownLease;
        }

        var outcome = AiReportOutcome.UnknownLease;
        await companies.RunInCompanyAsync(
            company,
            async (services, token) =>
                outcome = await services.GetRequiredService<AiJobReporting>().ApplyAsync(leaseId, report, token),
            cancellationToken);
        return outcome;
    }
}
