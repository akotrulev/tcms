using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Execution.Attachments;
using Tcms.Execution.Defects;
using Tcms.Execution.Executions;
using Tcms.Execution.History;
using Tcms.Execution.Ingestion;
using Tcms.Execution.Mappings;
using Tcms.Execution.Plans;
using Tcms.Execution.Runs;
using Tcms.Execution.Schedules;
using Tcms.Execution.Statistics;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Execution;

public static class ExecutionServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>execution</c> module: its twelve mappings on <c>TcmsDbContext</c>'s model, its plan, run, execution,
    /// evidence, defect-link, statistics, history, ingestion and automation-mapping services, the four report parsers, the tracker backstop, the run schedules and their firing job, and the plan
    /// <see cref="IReviewSubjectDirectory"/> and <see cref="IReviewImpactSource"/> <c>Tcms.Project</c> resolves as
    /// <c>IEnumerable&lt;T&gt;</c>.
    /// </summary>
    public static IServiceCollection AddTcmsExecution(this IServiceCollection services)
    {
        services.RegisterModule(typeof(ExecutionServiceCollectionExtensions).Assembly);
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReviewSubjectDirectory, PlanReviewSubjects>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReviewImpactSource, PlanRunGateImpact>());
        services.TryAddScoped<ICaseFacts, CaseFacts>();
        services.AddScoped<ProjectScope>();
        services.AddScoped<ConfigurationService>();
        services.AddScoped<IConfigurationService>(provider => provider.GetRequiredService<ConfigurationService>());
        services.AddScoped<ExecutionPeople>();
        services.AddScoped<ResultStatuses>();
        services.AddScoped<ExecutionViews>();
        services.AddScoped<RunService>();
        services.AddScoped<IRunService>(provider => provider.GetRequiredService<RunService>());
        services.AddScoped<RunCreateService>();
        services.AddScoped<IRunCreateService>(provider => provider.GetRequiredService<RunCreateService>());
        services.AddScoped<RunCloneService>();
        services.AddScoped<RunStatusService>();
        services.AddScoped<IRunStatusService>(provider => provider.GetRequiredService<RunStatusService>());
        services.AddScoped<ExecutionTargets>();
        services.AddScoped<ExecutionService>();
        services.AddScoped<IExecutionService>(provider => provider.GetRequiredService<ExecutionService>());
        services.AddScoped<ExecutionAssignmentService>();
        services.AddScoped<ExecutionBulkAssignService>();
        services.AddScoped<EvidenceViews>();
        services.AddScoped<EvidenceService>();
        services.AddScoped<IEvidenceService>(provider => provider.GetRequiredService<EvidenceService>());
        services.AddScoped<DefectLinkService>();
        services.AddScoped<IDefectLinkService>(provider => provider.GetRequiredService<DefectLinkService>());
        services.AddOutboxHandler<TrackerIssueCreatedPayload, TrackerDefectLinkBackstop>(OutboxEvents.TrackerIssueCreated);
        services.AddScoped<PlanService>();
        services.AddScoped<PlanCreateService>();
        services.AddScoped<IPlanCreateService>(provider => provider.GetRequiredService<PlanCreateService>());
        services.AddScoped<PlanUpdateService>();
        services.AddScoped<PlanCloneService>();
        services.AddScoped<PlanStatusService>();
        services.AddScoped<IPlanStatusService>(provider => provider.GetRequiredService<PlanStatusService>());
        services.AddScoped<PlanArchiveService>();
        services.AddScoped<PlanDeleteService>();
        services.AddScoped<RollupFacts>();
        services.AddScoped<PlanListStatistics>();
        services.AddScoped<IPlanStatistics, PlanStatisticsService>();
        services.AddScoped<CaseHistoryService>();
        services.AddScoped<ISuiteHistory, SuiteHistoryService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IReportParser, JUnitReportParser>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IReportParser, TestNgReportParser>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IReportParser, AllureReportParser>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IReportParser, CucumberReportParser>());
        services.AddSingleton<ReportParsers>();
        services.AddScoped<AutomationMatcher>();
        services.AddScoped<IngestionService>();
        services.AddScoped<IIngestionService>(provider => provider.GetRequiredService<IngestionService>());
        services.AddScoped<IngestionReadService>();
        services.AddScoped<AutomationMappingService>();
        services.AddOptions<RunScheduleOptions>().BindConfiguration(RunScheduleOptions.SectionName).ValidateOnStart();
        services.AddScoped<RunScheduleService>();
        services.AddScoped<IRunScheduleService>(provider => provider.GetRequiredService<RunScheduleService>());
        services.AddScoped<IRunScheduleFiring, RunScheduleFiring>();
        services.AddSingleton<IRunSchedulePass, RunSchedulePass>();
        services.AddHostedService<RunScheduleJob>();
        return services;
    }
}
