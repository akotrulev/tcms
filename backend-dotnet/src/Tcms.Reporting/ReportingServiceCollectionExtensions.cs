using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Tcms.Reporting.Analytics;
using Tcms.Reporting.Pending;
using Tcms.Tenancy;

namespace Tcms.Reporting;

public static class ReportingServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>reporting</c> module: its three mappings on <c>TcmsDbContext</c>'s model, the fact-log and rollup
    /// services with their scheduled job and results handler, the three report computations, their registry and header, the
    /// three renderers and their registry, the saved definitions, the delivery analytics, and the report job services,
    /// <c>Pending*</c> until plan 031 B7.
    /// </summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">Read here for <c>Tcms:Reporting:Enabled</c> alone: off, neither the job nor the handler exists.</param>
    public static IServiceCollection AddTcmsReporting(this IServiceCollection services, IConfiguration? configuration = null)
    {
        services.RegisterModule(typeof(ReportingServiceCollectionExtensions).Assembly);
        services.AddOptions<ReportingOptions>().BindConfiguration(ReportingOptions.SectionName).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<ReportingOptions>, ReportingOptionsValidator>());
        services.TryAddScoped<ExecutionSource>();
        services.TryAddScoped<IExecutionSource>(provider => provider.GetRequiredService<ExecutionSource>());
        services.TryAddScoped<DocumentationSource>();
        services.TryAddScoped<IDocumentationSource>(provider => provider.GetRequiredService<DocumentationSource>());
        services.TryAddScoped<IExecutionFactRefresh, ExecutionFactRefreshService>();
        services.TryAddScoped<IRollupRefresh, RollupRefreshService>();
        services.TryAddScoped<AggregateExecutionReport>();
        services.TryAddScoped<IAggregateExecutionReport>(provider => provider.GetRequiredService<AggregateExecutionReport>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReportComputation, AggregateExecutionReport>(
            provider => provider.GetRequiredService<AggregateExecutionReport>()));
        services.TryAddScoped<RunSummaryReport>();
        services.TryAddScoped<IRunSummaryReport>(provider => provider.GetRequiredService<RunSummaryReport>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReportComputation, RunSummaryReport>(
            provider => provider.GetRequiredService<RunSummaryReport>()));
        services.TryAddScoped<CoverageMatrixReport>();
        services.TryAddScoped<ICoverageMatrixReport>(provider => provider.GetRequiredService<CoverageMatrixReport>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReportComputation, CoverageMatrixReport>(
            provider => provider.GetRequiredService<CoverageMatrixReport>()));
        services.TryAddScoped<ReportComputations>();
        services.TryAddScoped<ReportTypes>();
        services.TryAddScoped<ReportHeaders>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IReportRenderer, HtmlReportRenderer>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IReportRenderer, MarkdownReportRenderer>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IReportRenderer, JsonReportRenderer>());
        services.TryAddSingleton<ReportRenderers>();
        services.TryAddScoped<ProjectScope>();
        services.TryAddScoped<ReportDefinitionService>();
        services.TryAddScoped<IDeliveryFacts, DeliveryFacts>();
        services.TryAddScoped<BurnUpService>();
        services.TryAddScoped<CycleTimeService>();
        services.TryAddScoped<FlowService>();
        services.TryAddScoped<IReportJobService, PendingReportJobService>();
        services.TryAddScoped<IReportJobRunner, PendingReportJobRunner>();
        services.TryAddScoped<IReportReadService, PendingReportReadService>();
        if (configuration?.GetValue(ReportingOptions.EnabledKey, true) ?? true)
        {
            services.TryAddSingleton<IExecutionFactPass, ExecutionFactPass>();
            services.AddHostedService<ExecutionFactJob>();
            services.AddOutboxHandler<ResultsChanged, FactRefreshOnResultsChanged>(OutboxEvents.ResultsChanged);
        }

        return services;
    }
}
