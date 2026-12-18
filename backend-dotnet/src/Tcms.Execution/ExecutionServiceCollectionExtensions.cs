using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Execution.Attachments;
using Tcms.Execution.Defects;
using Tcms.Execution.Executions;
using Tcms.Execution.History;
using Tcms.Execution.Pending;
using Tcms.Execution.Plans;
using Tcms.Execution.Runs;
using Tcms.Execution.Statistics;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Execution;

public static class ExecutionServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>execution</c> module: its twelve mappings on <c>TcmsDbContext</c>'s model, its plan, run, execution,
    /// evidence, defect-link, statistics and history services, the tracker backstop, and the plan
    /// <see cref="IReviewSubjectDirectory"/> and <see cref="IReviewImpactSource"/> <c>Tcms.Project</c> resolves as
    /// <c>IEnumerable&lt;T&gt;</c>. <see cref="IRunScheduleFiring"/> is pending until plan 028 B9.
    /// </summary>
    public static IServiceCollection AddTcmsExecution(this IServiceCollection services)
    {
        services.RegisterModule(typeof(ExecutionServiceCollectionExtensions).Assembly);
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReviewSubjectDirectory, PlanReviewSubjects>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReviewImpactSource, PlanRunGateImpact>());
        services.TryAddScoped<ICaseFacts, CaseFacts>();
        services.AddScoped<ProjectScope>();
        services.AddScoped<ConfigurationService>();
        services.AddScoped<ExecutionPeople>();
        services.AddScoped<ResultStatuses>();
        services.AddScoped<ExecutionViews>();
        services.AddScoped<RunService>();
        services.AddScoped<RunCreateService>();
        services.AddScoped<RunCloneService>();
        services.AddScoped<RunStatusService>();
        services.AddScoped<ExecutionTargets>();
        services.AddScoped<ExecutionService>();
        services.AddScoped<ExecutionAssignmentService>();
        services.AddScoped<ExecutionBulkAssignService>();
        services.AddScoped<EvidenceViews>();
        services.AddScoped<EvidenceService>();
        services.AddScoped<DefectLinkService>();
        services.AddOutboxHandler<TrackerIssueCreatedPayload, TrackerDefectLinkBackstop>(OutboxEvents.TrackerIssueCreated);
        services.AddScoped<PlanService>();
        services.AddScoped<PlanCreateService>();
        services.AddScoped<PlanUpdateService>();
        services.AddScoped<PlanCloneService>();
        services.AddScoped<PlanStatusService>();
        services.AddScoped<PlanArchiveService>();
        services.AddScoped<PlanDeleteService>();
        services.AddScoped<RollupFacts>();
        services.AddScoped<PlanListStatistics>();
        services.AddScoped<IPlanStatistics, PlanStatisticsService>();
        services.AddScoped<CaseHistoryService>();
        services.AddScoped<ISuiteHistory, SuiteHistoryService>();
        services.TryAddScoped<IRunScheduleFiring, PendingRunScheduleFiring>();
        return services;
    }
}
