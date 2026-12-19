using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Reporting.Pending;
using Tcms.Tenancy;

namespace Tcms.Reporting;

public static class ReportingServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>reporting</c> module: its three mappings on <c>TcmsDbContext</c>'s model, the fact-log and rollup
    /// services, <c>Pending*</c> until plan 031 B2, and the report computations, <c>Pending*</c> until B3 and B4.
    /// </summary>
    public static IServiceCollection AddTcmsReporting(this IServiceCollection services)
    {
        services.RegisterModule(typeof(ReportingServiceCollectionExtensions).Assembly);
        services.TryAddScoped<IExecutionFactRefresh, PendingExecutionFactRefresh>();
        services.TryAddScoped<IRollupRefresh, PendingRollupRefresh>();
        services.TryAddScoped<IExecutionSource, PendingExecutionSource>();
        services.TryAddScoped<IDocumentationSource, PendingDocumentationSource>();
        services.TryAddScoped<IAggregateExecutionReport, PendingAggregateExecutionReport>();
        services.TryAddScoped<IRunSummaryReport, PendingRunSummaryReport>();
        services.TryAddScoped<ICoverageMatrixReport, PendingCoverageMatrixReport>();
        return services;
    }
}
