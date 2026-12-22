using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tcms.Http.Contract;
using Tcms.Tenancy.Jobs;

namespace Tcms.Assist;

/// <summary>The gateway's claim across companies, one company at a time, each in its own scope.</summary>
internal sealed partial class GatewayClaim(CompanyJobScope companies, ClaimRotation rotation, ILogger<GatewayClaim> logger)
{
    /// <returns>Null when no company has a job that may run now.</returns>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "One company's broken row must not stop every other company's jobs; it is logged with the company id. Shutdown is not caught.")]
    public async Task<AiJobClaimed?> NextAsync(CancellationToken cancellationToken)
    {
        using var activity = AssistTelemetry.Source.StartActivity(AssistTelemetry.ClaimSpan);
        foreach (var companyId in rotation.Order(await companies.CompanyIdsAsync(cancellationToken)))
        {
            try
            {
                AiJobClaimed? claimed = null;
                await companies.RunInCompanyAsync(
                    companyId,
                    async (services, token) => claimed = await services.GetRequiredService<ServerAgentClaim>().TryAsync(token),
                    cancellationToken);
                if (claimed is not null)
                {
                    rotation.Served(companyId);
                    return claimed;
                }
            }
            catch (Exception failure) when (!cancellationToken.IsCancellationRequested)
            {
                LogCompanyFailed(logger, failure, companyId);
            }
        }

        return null;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The AI job claim failed for company {CompanyId}; trying the next")]
    private static partial void LogCompanyFailed(ILogger logger, Exception failure, Guid companyId);
}
